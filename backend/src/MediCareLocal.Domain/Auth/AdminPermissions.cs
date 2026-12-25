namespace MediCareLocal.Domain.Auth;

/// <summary>The rights that the root admin gives to other admins, as <c>Permissions</c> in <c>openapi.yaml</c>.</summary>
public static class AdminPermissions
{
    public const string Approve = "admin.approve";
    public const string Settings = "admin.settings";
    public const string Audit = "admin.audit";
    public const string Support = "admin.support";
    public const string Privacy = "admin.privacy";

    public static readonly IReadOnlyList<string> All = [Approve, Settings, Audit, Support, Privacy];

    /// <summary>Each one once, and always in the same order.</summary>
    public static IReadOnlyList<string> InOrder(IReadOnlyList<string> permissions) =>
        permissions.Except(All).Any()
            ? throw new ArgumentException("This permission does not exist.", nameof(permissions))
            : [.. All.Where(permissions.Contains)];
}
