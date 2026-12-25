using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Api.Auth;

/// <summary>
/// The access policies, with the names of <c>x-policy</c> in <c>docs/api/openapi.yaml</c>. Every endpoint
/// names one with <c>[Authorize(Policies.Patient)]</c>, or is open with <c>[AllowAnonymous]</c>.
/// A policy checks the role only. Whose data it is comes from the ids in the token.
/// </summary>
public static class Policies
{
    public const string Patient = "patient";
    public const string Authenticated = "authenticated";
    public const string Doctor = "doctor";
    public const string ClinicAdmin = "clinicAdmin";
    public const string ClinicStaff = "clinicStaff";
    public const string DoctorOrClinicAdmin = "doctorOrClinicAdmin";
    public const string DoctorOrClinicStaff = "doctorOrClinicStaff";
    public const string PatientOrClinicStaff = "patientOrClinicStaff";
    public const string RootAdmin = "rootAdmin";
    public const string AdminApprove = AdminPermissions.Approve;
    public const string AdminSettings = AdminPermissions.Settings;
    public const string AdminAudit = AdminPermissions.Audit;
    public const string AdminSupport = AdminPermissions.Support;
    public const string AdminPrivacy = AdminPermissions.Privacy;

    /// <summary>No person: the messaging provider, which signs what it sends. See <see cref="Notifications.ProviderSignature"/>.</summary>
    public const string ProviderSignature = "providerSignature";

    internal static readonly IReadOnlyDictionary<string, UserRole[]> Roles = new Dictionary<string, UserRole[]>
    {
        [Patient] = [UserRole.Patient],
        [Doctor] = [UserRole.Doctor],
        [ClinicAdmin] = [UserRole.ClinicAdmin],
        [ClinicStaff] = [UserRole.ClinicAdmin, UserRole.FrontDesk],
        [DoctorOrClinicAdmin] = [UserRole.Doctor, UserRole.ClinicAdmin],
        [DoctorOrClinicStaff] = [UserRole.Doctor, UserRole.ClinicAdmin, UserRole.FrontDesk],
        [PatientOrClinicStaff] = [UserRole.Patient, UserRole.ClinicAdmin, UserRole.FrontDesk],
        [RootAdmin] = [UserRole.RootAdmin],
    };
}
