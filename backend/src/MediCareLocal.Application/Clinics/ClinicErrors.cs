using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Clinics;

internal static class ClinicErrors
{
    public static readonly Error NotFound = new(ErrorCode.NotFound, "This clinic does not exist.");
    public static readonly Error NotActive = new(ErrorCode.InvalidStateChange, "This clinic is not approved.");
    public static readonly Error WrongStatus = new(ErrorCode.InvalidStateChange, "The status of this clinic does not allow this decision.");
    public static readonly Error OwnerNotConfirmed = new(
        ErrorCode.OwnerNotConfirmed, "The owner has not opened the invitation, or has not accepted the privacy notice.");

    public static readonly Error ReasonRequired = new(ErrorCode.ReasonRequired, "Say why.")
    {
        Fields = new Dictionary<string, string> { ["reason"] = "Needed." },
    };

    public static readonly Error Closed = new(ErrorCode.InvalidStateChange, "This clinic is closed.");
}
