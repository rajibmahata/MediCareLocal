namespace MediCareLocal.Application.Results;

/// <summary>
/// The error codes of <c>docs/api/openapi.yaml</c>, where <c>SlotUnavailable</c> is written as
/// <c>SLOT_UNAVAILABLE</c>. Change the contract first. A test compares the two lists.
/// </summary>
public enum ErrorCode
{
    ValidationFailed,
    NotFound,
    Unauthenticated,
    Forbidden,
    RateLimited,
    ProfileRequired,
    OtpInvalid,
    LoginFailed,
    TotpRequired,
    TotpSetupRequired,
    LinkInvalid,
    PasswordLeaked,
    RegistrationNumberRequired,
    ReasonRequired,
    InvalidStateChange,
    OwnerNotConfirmed,
    DoctorNotConfirmed,
    CertificateMissing,
    ScheduleOverlap,
    SessionInUse,
    SlotUnavailable,
    HoldInvalid,
    HoldExpired,
    HoldLimitReached,
    BookingLimitReached,
    ReviewNotAllowed,
    ConsentRequired,
    HideLimitReached,
    InUse,
    LastRootAdmin,
    FileNotAccepted,
    InternalError,
}
