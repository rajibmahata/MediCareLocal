namespace MediCareLocal.Domain.Privacy;

public enum ConsentSubject
{
    Patient,
    Staff,
}

/// <summary>The purposes of section 3 in <c>docs/SECURITY_PRIVACY.md</c>.</summary>
public static class ConsentPurposes
{
    public const string AccountBooking = "account_booking";
    public const string WhatsappMessages = "whatsapp_messages";
}

/// <summary>Who agreed to what, when, and which text they saw in which language.</summary>
public sealed class Consent(
    string id, ConsentSubject subjectType, string subjectId, string purpose, string noticeVersion, Locale locale, DateTime grantedAt)
{
    public string Id { get; } = id;

    public ConsentSubject SubjectType { get; } = subjectType;

    public string SubjectId { get; } = subjectId;

    public string Purpose { get; } = purpose;

    public string NoticeVersion { get; } = noticeVersion;

    public Locale Locale { get; } = locale;

    public DateTime GrantedAt { get; } = grantedAt;
}
