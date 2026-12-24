using FluentValidation;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <param name="Email">The login name.</param>
/// <param name="Password">Asked for each time, because a role that needs a second factor gets no token before this is done.</param>
/// <param name="Code">Empty to start. The first code of the authenticator app to confirm.</param>
public sealed record EnrolTotp(string Email, string Password, string? Code);

/// <param name="OtpauthUri">For the QR code. Only after the start.</param>
/// <param name="Confirmed">The second factor is ready, and the same code can be used to log in.</param>
public sealed record TotpEnrolment(string? OtpauthUri, bool Confirmed);

internal sealed class EnrolTotpValidator : AbstractValidator<EnrolTotp>
{
    public EnrolTotpValidator()
    {
        RuleFor(request => request.Email).MustBeEmail();
        RuleFor(request => request.Password).MustBeGiven();
        When(request => request.Code is not null, () => RuleFor(request => request.Code!).MustBeTotpCode());
    }
}

/// <summary>Sets up the second factor in two steps: get a secret, and prove that the app has it.</summary>
public sealed class EnrolTotpHandler(
    IUnitOfWork unitOfWork,
    IStaffUserRepository staff,
    StaffPasswordCheck passwordCheck,
    UserSessions sessions,
    ISecrets secrets,
    IAppInfo app,
    TimeProvider time)
{
    private static readonly EnrolTotpValidator Validator = new();
    private static readonly Error Refused = new(ErrorCode.LoginFailed, "Wrong email or password, or too many tries.");
    private static readonly Error AlreadyDone = new(ErrorCode.InvalidStateChange, "The second factor is already set up.");
    private static readonly Error WrongCode = new(ErrorCode.OtpInvalid, "The code is wrong, or the setup was not started.");

    private enum Outcome
    {
        Refused,
        AlreadyDone,
        WrongCode,
        Started,
        Confirmed,
    }

    public async Task<Result<TotpEnrolment>> HandleAsync(EnrolTotp request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        var secret = Totp.NewSecret();
        var enrolment = await unitOfWork.RunAsync(
            (transaction, cancel) => RunAsync(transaction, request, secret, cancel), cancellationToken);
        return enrolment.Value switch
        {
            Outcome.Started => new TotpEnrolment(Totp.Uri(secret, app.ProductName, StaffEmail.Normalize(request.Email)), Confirmed: false),
            Outcome.Confirmed => new TotpEnrolment(null, Confirmed: true),
            Outcome.AlreadyDone => AlreadyDone,
            Outcome.WrongCode => WrongCode,
            _ => Refused,
        };
    }

    private async Task<Result<Outcome>> RunAsync(
        ITransaction transaction, EnrolTotp request, string newSecret, CancellationToken cancellationToken)
    {
        if (await passwordCheck.FindAsync(transaction, request.Email, request.Password, cancellationToken) is not { } user)
        {
            return Outcome.Refused;
        }

        if (user.HasTotp)
        {
            return Outcome.AlreadyDone;
        }

        if (request.Code is null)
        {
            user.StartTotp(secrets.Encrypt(StaffSecrets.Totp, newSecret));
            await SaveAsync(transaction, user, "STAFF_TOTP_STARTED", "totpSecret", cancellationToken);
            return Outcome.Started;
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (user.TotpSecret is null || Totp.Match(secrets.Decrypt(StaffSecrets.Totp, user.TotpSecret), request.Code, now, after: 0) is null)
        {
            return Outcome.WrongCode;
        }

        user.ConfirmTotp(now);
        await SaveAsync(transaction, user, "STAFF_TOTP_CONFIRMED", "totpConfirmedAt", cancellationToken);

        // Somebody who only knew the password may still be logged in.
        await sessions.EndAllAsync(transaction, UserType.Staff, user.Id, cancellationToken);
        return Outcome.Confirmed;
    }

    private async Task SaveAsync(
        ITransaction transaction, StaffUser user, string action, string field, CancellationToken cancellationToken)
    {
        await staff.SaveAsync(user, cancellationToken);
        transaction.Audit(new AuditEntry(action, "staffUser", user.Id, field));
    }
}
