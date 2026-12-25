using System.Text.Json.Serialization;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Api.Admin;

/// <summary><see cref="AdminPermissions"/> for JSON, so that an unknown name is refused when the request is read.</summary>
[JsonConverter(typeof(AdminRightConverter))]
public enum AdminRight
{
    [JsonStringEnumMemberName(AdminPermissions.Approve)]
    Approve,

    [JsonStringEnumMemberName(AdminPermissions.Settings)]
    Settings,

    [JsonStringEnumMemberName(AdminPermissions.Audit)]
    Audit,

    [JsonStringEnumMemberName(AdminPermissions.Support)]
    Support,

    [JsonStringEnumMemberName(AdminPermissions.Privacy)]
    Privacy,
}

internal sealed class AdminRightConverter() : JsonStringEnumConverter<AdminRight>(namingPolicy: null, allowIntegerValues: false);

internal static class AdminRightNames
{
    private static readonly Dictionary<AdminRight, string> Names = new()
    {
        [AdminRight.Approve] = AdminPermissions.Approve,
        [AdminRight.Settings] = AdminPermissions.Settings,
        [AdminRight.Audit] = AdminPermissions.Audit,
        [AdminRight.Support] = AdminPermissions.Support,
        [AdminRight.Privacy] = AdminPermissions.Privacy,
    };

    public static string[] ToNames(this IEnumerable<AdminRight> permissions) => [.. permissions.Select(permission => Names[permission])];

    public static AdminRight[] ToRights(this IReadOnlyList<string> names) =>
        [.. Names.Where(permission => names.Contains(permission.Value)).Select(permission => permission.Key)];
}
