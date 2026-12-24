using FluentValidation;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <param name="Email">The login name.</param>
/// <param name="Password">The password.</param>
/// <param name="TotpCode">From the authenticator app. The answer says when it is needed.</param>
public sealed record StaffLogin(string Email, string Password, string? TotpCode);

internal sealed class StaffLoginValidator : AbstractValidator<StaffLogin>
{
    public StaffLoginValidator()
    {
        RuleFor(request => request.Email).MustBeEmail();
        RuleFor(request => request.Password).MustBeGiven();
        When(request => request.TotpCode is not null, () => RuleFor(request => request.TotpCode!).MustBeTotpCode());
    }
}

/// <summary>Logs in with email and password, and with a second factor for the roles that need one or have one.</summary>
public sealed class StaffLoginHandler(
    IUnitOfWork unitOfWork,
    IStaffUserRepository staff,
    StaffPasswordCheck passwordCheck,
    ISecrets secrets,
    IAccessTokens tokens,
    TimeProvider time)
{
    private static readonly StaffLoginValidator Validator = new();

    // One answer for an unknown email, a wrong password, a wrong code and a locked account.
    private static readonly Error Refused = new(ErrorCode.LoginFailed, "Wrong email, password or code, or too many tries.");

    private static readonly Error CodeNeeded = new(ErrorCode.TotpRequired, "Send the code of the authenticator app too.");

    private static readonly Error SetupNeeded = new(ErrorCode.TotpSetupRequired, "This role needs a second factor. Set it up first.");

    private enum Outcome
    {
        Refused,
        CodeNeeded,
        SetupNeeded,
        LoggedIn,
    }

    public async Task<Result<AccessToken>> HandleAsync(StaffLogin request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        // A failed login must be counted, so the work succeeds with an outcome that is refused here.
        var checkedLogin = await unitOfWork.RunAsync(
            (transaction, cancel) => CheckAsync(transaction, request, cancel), cancellationToken);
        var (outcome, user) = checkedLogin.Value;
        return outcome switch
        {
            Outcome.LoggedIn => tokens.Issue(user!.Id, user.Role, user.Scope),
            Outcome.CodeNeeded => CodeNeeded,
            Outcome.SetupNeeded => SetupNeeded,
            _ => Refused,
        };
    }

    private async Task<Result<(Outcome Outcome, StaffUser? User)>> CheckAsync(
        ITransaction transaction, StaffLogin request, CancellationToken cancellationToken)
    {
        if (await passwordCheck.FindAsync(transaction, request.Email, request.Password, cancellationToken) is not { } user)
        {
            return (Outcome.Refused, null);
        }

        long? step = null;
        if (user.HasTotp)
        {
            if (request.TotpCode is null)
            {
                return (Outcome.CodeNeeded, null);
            }

            var secret = secrets.Decrypt(StaffSecrets.Totp, user.TotpSecret!);
            step = Totp.Match(secret, request.TotpCode, time.GetUtcNow().UtcDateTime, after: user.TotpLastStep);
            if (step is null)
            {
                await passwordCheck.RefuseAsync(transaction, user, cancellationToken);
                return (Outcome.Refused, null);
            }
        }
        else if (user.NeedsTotp)
        {
            return (Outcome.SetupNeeded, null);
        }

        user.LogIn(step);
        await staff.SaveAsync(user, cancellationToken);
        transaction.Audit(new AuditEntry("STAFF_LOGGED_IN", "staffUser", user.Id));
        return (Outcome.LoggedIn, user);
    }
}
