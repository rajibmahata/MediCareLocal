namespace MediCareLocal.IntegrationTests.Access;

/// <summary>
/// At least one case for every endpoint that reaches the data of one patient, doctor, clinic or login. The test
/// <c>EveryTenantEndpoint_HasATenantCase</c> fails when one is missing. Example:
/// <code>
/// new("cancelSession", StrangerGets.NotFound, async (database, owner, caller) =>
/// {
///     var id = await SaveSession(database, owner);
///     return new TenantAttempt(id, new HttpRequestMessage(HttpMethod.Post, $"/api/v1/sessions/{id}/cancel"));
/// })
/// </code>
/// </summary>
internal static class TenantCases
{
    // Empty until the first such endpoint is built.
    public static readonly IReadOnlyList<TenantCase> All = [];

    /// <summary>Endpoints that need no case, each with the reason. Keep it short: every line is a place that nobody checks.</summary>
    public static readonly IReadOnlyDictionary<string, string> Exempt = new Dictionary<string, string>
    {
        ["logout"] = "It ends the session of the cookie, and names or returns no record.",
    };
}
