using MediCareLocal.Application.Access;

namespace MediCareLocal.Application.Transactions;

public enum ActorType
{
    Anonymous,
    Patient,
    Staff,
    System,
}

/// <summary>Who does something. Anonymous and System have no id.</summary>
public sealed record Actor(ActorType Type, string? Id)
{
    public static readonly Actor Anonymous = new(ActorType.Anonymous, null);
    public static readonly Actor System = new(ActorType.System, null);
}

/// <summary>Who started the current work, and the id that links its error, logs and audit records.</summary>
public interface ICaller
{
    Actor Actor { get; }

    /// <summary>Whose data the caller may reach.</summary>
    Tenant Tenant { get; }

    string TraceId { get; }
}
