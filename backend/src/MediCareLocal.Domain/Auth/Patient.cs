namespace MediCareLocal.Domain.Auth;

public enum PatientStatus
{
    Active,

    /// <summary>The consent for the account is withdrawn. Nobody can log in, and erasure follows.</summary>
    Closed,

    Erased,
}

/// <summary>An adult with an account. There is no medical field here, and there must never be one.</summary>
public sealed class Patient(
    string id, string name, string email, string phone, DateTime phoneVerifiedAt, Locale locale, DateTime adultConfirmedAt, PatientStatus status)
{
    public string Id { get; } = id;

    public string Name { get; } = name;

    public string Email { get; } = email;

    public string Phone { get; } = phone;

    public DateTime PhoneVerifiedAt { get; } = phoneVerifiedAt;

    public Locale Locale { get; } = locale;

    public DateTime AdultConfirmedAt { get; } = adultConfirmedAt;

    public PatientStatus Status { get; private set; } = status;

    /// <summary>The person has just proved the phone with a code and confirmed to be 18 or older.</summary>
    public static Patient Register(string id, string name, string email, string phone, Locale locale, DateTime now) =>
        new(id, name, email, phone, phoneVerifiedAt: now, locale, adultConfirmedAt: now, PatientStatus.Active);

    public void Close()
    {
        if (Status != PatientStatus.Active)
        {
            throw new InvalidOperationException("Only an active account can be closed.");
        }

        Status = PatientStatus.Closed;
    }
}
