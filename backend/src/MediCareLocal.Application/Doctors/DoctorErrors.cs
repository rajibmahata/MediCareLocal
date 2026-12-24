using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Doctors;

internal static class DoctorErrors
{
    public static readonly Error NotFound = new(ErrorCode.NotFound, "This doctor does not exist.");
    public static readonly Error Closed = new(ErrorCode.InvalidStateChange, "The account of this doctor is closed.");
    public static readonly Error AlreadyLinked = new(ErrorCode.InUse, "This doctor already works at this clinic.");
    public static readonly Error LinkNotFound = new(ErrorCode.NotFound, "This link does not exist.");
    public static readonly Error LinkAnswered = new(ErrorCode.InvalidStateChange, "This request was answered already.");

    public static readonly Error WrongStatus = new(ErrorCode.InvalidStateChange, "The status of this doctor does not allow this.");
    public static readonly Error ChangedMeanwhile = new(ErrorCode.InvalidStateChange, "The details have changed. Read them again before the approval.");
    public static readonly Error RegistrationInUse = new(ErrorCode.InUse, "Another doctor has this registration.");
    public static readonly Error NotConfirmed = new(
        ErrorCode.DoctorNotConfirmed, "The doctor has not opened the invitation, or has not accepted the privacy notice.");

    public static readonly Error CertificateMissing = new(ErrorCode.CertificateMissing, "There is no certificate to check.");
    public static readonly Error CertificateNotFound = new(ErrorCode.NotFound, "There is no certificate.");
    public static readonly Error FileNotAccepted = new(ErrorCode.FileNotAccepted, "A JPEG, PNG or PDF of at most 5 MB.")
    {
        Fields = new Dictionary<string, string> { ["file"] = "A JPEG, PNG or PDF of at most 5 MB." },
    };

    public static readonly Error ReasonRequired = new(ErrorCode.ReasonRequired, "Say why.")
    {
        Fields = new Dictionary<string, string> { ["reason"] = "Needed." },
    };

    public static readonly Error CategoryUnknown = new(ErrorCode.ValidationFailed, "One or more fields are not valid.")
    {
        Fields = new Dictionary<string, string> { ["categoryId"] = "There is no such category." },
    };
}
