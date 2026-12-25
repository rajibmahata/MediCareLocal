using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Clinics;

internal static class ClinicErrors
{
    public static readonly Error NotFound = new(ErrorCode.NotFound, "This clinic does not exist.");
    public static readonly Error NotActive = new(ErrorCode.InvalidStateChange, "This clinic is not approved.");
    public static readonly Error Closed = new(ErrorCode.InvalidStateChange, "This clinic is closed.");
}
