using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Bookings;

internal static class BookingErrors
{
    public static readonly Error NotFound = new(ErrorCode.NotFound, "This booking does not exist.");
    public static readonly Error NotActive = new(ErrorCode.Forbidden, "The account of this patient is not active.");
    public static readonly Error WrongStatus = new(ErrorCode.InvalidStateChange, "The status of this booking does not allow this.");
    public static readonly Error Started = new(ErrorCode.InvalidStateChange, "This visit has started.");

    public static readonly Error KeyUsed = new(ErrorCode.ValidationFailed, "One or more fields are not valid.")
    {
        Fields = new Dictionary<string, string> { ["idempotency-Key"] = "This key was used for another booking." },
    };

    public static readonly Error OtherDoctor = new(ErrorCode.ValidationFailed, "One or more fields are not valid.")
    {
        Fields = new Dictionary<string, string> { ["slotId"] = "Choose a time of the same doctor at the same clinic." },
    };
}
