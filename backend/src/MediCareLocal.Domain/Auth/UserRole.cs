namespace MediCareLocal.Domain.Auth;

/// <summary>Written as <c>CLINIC_ADMIN</c> in the API, in access tokens and in the database.</summary>
public enum UserRole
{
    Patient,
    Doctor,
    FrontDesk,
    ClinicAdmin,
    Admin,
    RootAdmin,
}
