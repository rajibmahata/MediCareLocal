namespace MediCareLocal.Application.Auth;

internal static class OtpPurposes
{
    public const string Phone = "otp.phone";
    public const string Code = "otp.code";

    // With the id, so that two people with the same code have different hashes.
    public static string CodeOf(string challengeId, string code) => $"{challengeId}:{code}";
}
