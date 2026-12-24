namespace MediCareLocal.Application.Auth;

public static class StaffEmail
{
    /// <summary>The email of a staff user is the login name, so upper and lower case are the same.</summary>
    public static string Normalize(string email) => email.ToLowerInvariant();
}
