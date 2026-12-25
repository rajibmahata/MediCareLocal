using MediCareLocal.Application.Results;

namespace MediCareLocal.Api.Errors;

/// <summary>The HTTP status of each error code. The meaning of each status is in the api-contract skill.</summary>
internal static class ErrorStatus
{
    public static int Of(ErrorCode code) => code switch
    {
        ErrorCode.OtpInvalid or ErrorCode.LinkInvalid => StatusCodes.Status400BadRequest,

        ErrorCode.Unauthenticated or ErrorCode.LoginFailed or ErrorCode.TotpRequired or ErrorCode.TotpSetupRequired
            => StatusCodes.Status401Unauthorized,

        ErrorCode.Forbidden => StatusCodes.Status403Forbidden,

        ErrorCode.NotFound => StatusCodes.Status404NotFound,

        ErrorCode.InvalidStateChange or ErrorCode.OwnerNotConfirmed or ErrorCode.DoctorNotConfirmed or ErrorCode.CertificateMissing
            or ErrorCode.ScheduleOverlap or ErrorCode.SessionInUse or ErrorCode.SlotUnavailable
            or ErrorCode.HoldInvalid or ErrorCode.HoldLimitReached or ErrorCode.BookingLimitReached
            or ErrorCode.ReviewNotAllowed or ErrorCode.ConsentRequired or ErrorCode.HideLimitReached or ErrorCode.InUse or ErrorCode.LastRootAdmin
            => StatusCodes.Status409Conflict,

        ErrorCode.HoldExpired => StatusCodes.Status410Gone,

        ErrorCode.ValidationFailed or ErrorCode.ProfileRequired or ErrorCode.RegistrationNumberRequired
            or ErrorCode.ReasonRequired or ErrorCode.FileNotAccepted or ErrorCode.PasswordLeaked
            => StatusCodes.Status422UnprocessableEntity,

        ErrorCode.RateLimited => StatusCodes.Status429TooManyRequests,

        ErrorCode.InternalError => StatusCodes.Status500InternalServerError,

        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "This code has no HTTP status."),
    };

    /// <summary>The error for an answer that has a status and no body, such as an address that does not exist.</summary>
    public static Error ToError(int status) => status switch
    {
        StatusCodes.Status401Unauthorized => new(ErrorCode.Unauthenticated, "Log in first."),
        StatusCodes.Status403Forbidden => new(ErrorCode.Forbidden, "This role may not do this."),
        StatusCodes.Status404NotFound => new(ErrorCode.NotFound, "Not found."),
        StatusCodes.Status429TooManyRequests => new(ErrorCode.RateLimited, "Too many requests."),
        >= StatusCodes.Status500InternalServerError => new(ErrorCode.InternalError, "Something went wrong."),
        _ => new(ErrorCode.ValidationFailed, "The request cannot be read."),
    };
}
