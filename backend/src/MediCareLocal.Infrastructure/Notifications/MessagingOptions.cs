namespace MediCareLocal.Infrastructure.Notifications;

public sealed class MessagingOptions
{
    public const string Section = "Messaging";

    /// <summary>Writes messages to the database and sends nothing.</summary>
    public const string Fake = "fake";

    /// <summary>
    /// Outside production, no value means <see cref="Fake"/>. Production must name its provider, so
    /// that a missing setting does not silently send nothing.
    /// </summary>
    public string Provider { get; set; } = "";

    // The real provider (D-11) is not chosen. It must be refused outside production when it is added.
    internal bool HasKnownProvider() => Provider == Fake;
}
