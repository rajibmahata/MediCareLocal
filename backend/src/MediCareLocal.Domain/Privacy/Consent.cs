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
    public const string PublicReview = "public_review";
    public const string StaffAccount = "staff_account";

    private static readonly string[] Patient = [AccountBooking, WhatsappMessages, PublicReview];
    private static readonly string[] Staff = [StaffAccount];

    public static IReadOnlyList<string> Of(ConsentSubject subject) => subject == ConsentSubject.Patient ? Patient : Staff;
}

/// <summary>
/// Who agreed to what, when, and which text they saw in which language. A new consent is a new
/// record, so the old ones stay as proof.
/// </summary>
public sealed class Consent(
    string id,
    ConsentSubject subjectType,
    string subjectId,
    string purpose,
    string noticeVersion,
    Locale locale,
    DateTime grantedAt,
    DateTime? withdrawnAt = null)
{
    public string Id { get; } = id;

    public ConsentSubject SubjectType { get; } = subjectType;

    public string SubjectId { get; } = subjectId;

    public string Purpose { get; } = purpose;

    public string NoticeVersion { get; } = noticeVersion;

    public Locale Locale { get; } = locale;

    public DateTime GrantedAt { get; } = grantedAt;

    public DateTime? WithdrawnAt { get; private set; } = withdrawnAt;

    public bool IsGranted => WithdrawnAt is null;

    public void Withdraw(DateTime now)
    {
        if (!IsGranted)
        {
            throw new InvalidOperationException("This consent is already withdrawn.");
        }

        WithdrawnAt = now;
    }
}
