namespace MediCareLocal.Application.Transactions;

/// <summary>One change for the audit log. The actor, trace id and time are added when it is saved.</summary>
public sealed class AuditEntry
{
    /// <param name="action">What happened, such as <c>BOOKING_CONFIRMED</c>.</param>
    /// <param name="entityType">What was changed, such as <c>booking</c>.</param>
    /// <param name="entityId">The id of what was changed.</param>
    /// <param name="changedFields">Names of the changed fields, such as <c>status</c>. Never their values.</param>
    public AuditEntry(string action, string entityType, string entityId, params string[] changedFields)
    {
        Action = SafeText.Constant(action);
        EntityType = SafeText.Field(entityType);
        EntityId = SafeText.Id(entityId);
        ChangedFields = [.. changedFields.Select(SafeText.Field)];
    }

    public string Action { get; }

    public string EntityType { get; }

    public string EntityId { get; }

    public IReadOnlyList<string> ChangedFields { get; }
}
