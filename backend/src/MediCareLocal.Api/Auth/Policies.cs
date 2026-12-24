namespace MediCareLocal.Api.Auth;

/// <summary>
/// The access policies, with the names of <c>x-policy</c> in <c>docs/api/openapi.yaml</c>. Every endpoint
/// names one with <c>[Authorize(Policies.Patient)]</c>, or is open with <c>[AllowAnonymous]</c>.
/// </summary>
public static class Policies
{
    public const string Patient = "patient";
    public const string Authenticated = "authenticated";
}
