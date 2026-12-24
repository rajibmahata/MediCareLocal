using System.Globalization;
using System.Security.Cryptography;
using FluentValidation;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

public sealed record RequestOtp(string Phone);

public sealed record OtpRequested(string ChallengeId, DateTime ExpiresAt);

internal sealed class RequestOtpValidator : AbstractValidator<RequestOtp>
{
    public RequestOtpValidator() =>
        RuleFor(request => request.Phone).NotNull().Matches(@"\A\+91[6-9][0-9]{9}\z").WithMessage("An Indian mobile number, as +91 and 10 digits.");
}

/// <summary>
/// Sends a login code. It never looks for the patient, so known and unknown phones cannot get a
/// different answer or a different response time.
/// </summary>
public sealed class RequestOtpHandler(
    IUnitOfWork unitOfWork, IOtpRepository otps, ISecrets secrets, IOtpSender sender, TimeProvider time)
{
    private const int Codes = 1_000_000;
    private static readonly RequestOtpValidator Validator = new();

    public async Task<Result<OtpRequested>> HandleAsync(RequestOtp request, CancellationToken cancellationToken)
    {
        if (Validator.Validate(request) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        var id = EntityId.New();
        var code = RandomNumberGenerator.GetInt32(Codes).ToString("D6", CultureInfo.InvariantCulture);
        var saved = await unitOfWork.RunAsync(
            (transaction, cancel) => SaveAsync(transaction, id, code, request.Phone, cancel), cancellationToken);

        // Only after the save, because the unit of work can run twice.
        if (saved.IsSuccess)
        {
            await sender.SendAsync(request.Phone, code, cancellationToken);
        }

        return saved;
    }

    private async Task<Result<OtpRequested>> SaveAsync(
        ITransaction transaction, string id, string code, string phone, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var limit = await otps.GetSendLimitAsync(secrets.Hash(OtpPurposes.Phone, phone), cancellationToken);
        if (!limit.TrySend(now, out var wait))
        {
            return new Error(ErrorCode.RateLimited, "Too many codes for this phone.") { RetryAfter = wait };
        }

        var challenge = OtpChallenge.Start(
            id,
            secrets.Encrypt(OtpPurposes.Phone, phone),
            secrets.Hash(OtpPurposes.Code, OtpPurposes.CodeOf(id, code)),
            now);
        await otps.SaveSendLimitAsync(limit, cancellationToken);
        await otps.AddAsync(challenge, cancellationToken);
        transaction.Audit(new AuditEntry("OTP_REQUESTED", "otpChallenge", id));
        return new OtpRequested(id, challenge.ExpiresAt);
    }
}
