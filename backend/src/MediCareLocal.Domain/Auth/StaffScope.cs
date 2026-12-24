namespace MediCareLocal.Domain.Auth;

/// <summary>What a staff user may reach. It goes into the access token, and never comes from a request.</summary>
/// <param name="ClinicId">The clinic of a clinic admin or the front desk.</param>
/// <param name="DoctorId">The doctor behind this login.</param>
/// <param name="Permissions">Of an admin, such as <c>admin.approve</c>. The root admin needs none.</param>
public sealed record StaffScope(string? ClinicId, string? DoctorId, IReadOnlyList<string> Permissions)
{
    public static readonly StaffScope Platform = new(null, null, []);

    public static StaffScope OfClinic(string clinicId) => new(clinicId, null, []);

    public static StaffScope OfDoctor(string doctorId) => new(null, doctorId, []);

    public static StaffScope OfAdmin(IReadOnlyList<string> permissions) => new(null, null, permissions);
}
