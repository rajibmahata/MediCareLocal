namespace MediCareLocal.Application.Access;

public enum TenantType
{
    /// <summary>Owns nothing: nobody is logged in, or the token does not say whose data it is for.</summary>
    None,
    Patient,
    Doctor,
    Clinic,

    /// <summary>Admins and the worker. They are not limited to one owner, so the policy is their only check.</summary>
    Platform,
}

/// <summary>
/// Whose data the caller may reach. It comes from the access token and never from a request. A use case
/// takes the ids for new records from here, and a repository limits its queries with it.
/// </summary>
public sealed record Tenant
{
    public static readonly Tenant None = new(TenantType.None, null);
    public static readonly Tenant Platform = new(TenantType.Platform, null);

    private Tenant(TenantType type, string? id)
    {
        Type = type;
        Id = id;
    }

    public TenantType Type { get; }

    /// <summary>Of the patient, doctor or clinic. The others have none.</summary>
    public string? Id { get; }

    public string? PatientId => Type == TenantType.Patient ? Id : null;

    public string? DoctorId => Type == TenantType.Doctor ? Id : null;

    public string? ClinicId => Type == TenantType.Clinic ? Id : null;

    /// <summary>Without an id there is no owner, so nothing can be reached.</summary>
    public static Tenant OfPatient(string? id) => Of(TenantType.Patient, id);

    public static Tenant OfDoctor(string? id) => Of(TenantType.Doctor, id);

    public static Tenant OfClinic(string? id) => Of(TenantType.Clinic, id);

    private static Tenant Of(TenantType type, string? id) => string.IsNullOrEmpty(id) ? None : new(type, id);
}
