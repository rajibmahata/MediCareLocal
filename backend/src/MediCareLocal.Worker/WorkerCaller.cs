using System.Diagnostics;
using MediCareLocal.Application.Access;
using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Worker;

/// <summary>The worker acts by itself. Each piece of work has its own scope, and so its own trace id.</summary>
internal sealed class WorkerCaller : ICaller
{
    public Actor Actor => Actor.System;

    public Tenant Tenant => Tenant.Platform;

    public string TraceId { get; } = (Activity.Current?.TraceId ?? ActivityTraceId.CreateRandom()).ToHexString();
}
