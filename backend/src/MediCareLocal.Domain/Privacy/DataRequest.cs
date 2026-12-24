namespace MediCareLocal.Domain.Privacy;

public enum DataRequestType
{
    Export,
    Erase,
    Correct,
}

public enum DataRequestStatus
{
    Received,
    Verified,
    Processing,
    Completed,
    Refused,
}

/// <summary>Something that a person asked us to do with their data, and by when. See section 4 of <c>docs/SECURITY_PRIVACY.md</c>.</summary>
public sealed class DataRequest(
    string id, ConsentSubject subjectType, string subjectId, DataRequestType type, DataRequestStatus status, DateTime dueAt)
{
    public static readonly TimeSpan ErasureTarget = TimeSpan.FromDays(30);

    public string Id { get; } = id;

    public ConsentSubject SubjectType { get; } = subjectType;

    public string SubjectId { get; } = subjectId;

    public DataRequestType Type { get; } = type;

    public DataRequestStatus Status { get; } = status;

    public DateTime DueAt { get; } = dueAt;

    /// <summary>Withdrawing the consent for the account leaves no reason to keep the data.</summary>
    public static DataRequest EraseAfterWithdrawal(string id, ConsentSubject subjectType, string subjectId, DateTime now) =>
        new(id, subjectType, subjectId, DataRequestType.Erase, DataRequestStatus.Received, now + ErasureTarget);
}
