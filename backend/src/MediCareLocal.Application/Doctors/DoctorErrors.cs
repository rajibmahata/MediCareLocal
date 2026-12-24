using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Doctors;

internal static class DoctorErrors
{
    public static readonly Error NotFound = new(ErrorCode.NotFound, "This doctor does not exist.");
    public static readonly Error Closed = new(ErrorCode.InvalidStateChange, "The account of this doctor is closed.");
    public static readonly Error AlreadyLinked = new(ErrorCode.InUse, "This doctor already works at this clinic.");
    public static readonly Error LinkNotFound = new(ErrorCode.NotFound, "This link does not exist.");
    public static readonly Error LinkAnswered = new(ErrorCode.InvalidStateChange, "This request was answered already.");

    public static readonly Error CategoryUnknown = new(ErrorCode.ValidationFailed, "One or more fields are not valid.")
    {
        Fields = new Dictionary<string, string> { ["categoryId"] = "There is no such category." },
    };
}
