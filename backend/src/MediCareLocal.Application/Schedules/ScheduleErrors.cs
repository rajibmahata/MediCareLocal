using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Schedules;

internal static class ScheduleErrors
{
    public static readonly Error LinkNotFound = new(ErrorCode.NotFound, "This link does not exist.");

    public static readonly Error CannotPlan = new(
        ErrorCode.InvalidStateChange, "The link has not been accepted or has ended, or the clinic or the doctor is not active.");

    // It does not say where the doctor is, because the caller can be another clinic.
    public static readonly Error Overlap = new(ErrorCode.ScheduleOverlap, "The doctor has another session at that time.");

    public static readonly Error InUse = new(ErrorCode.SessionInUse, "A session that this would cancel has bookings.");

    public static Error Invalid(string field, string problem) => new(ErrorCode.ValidationFailed, "One or more fields are not valid.")
    {
        Fields = new Dictionary<string, string> { [field] = problem },
    };
}
