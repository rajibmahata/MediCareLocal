using System.Net;
using System.Net.Http.Headers;
using MediCareLocal.Application.Auth;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Access;

/// <summary>Somebody who is logged in, with the clinic, the doctor and the patient of their records.</summary>
internal sealed record TenantOwner(UserRole Role, string StaffUserId, string ClinicId, string DoctorId, string PatientId)
{
    /// <summary>The id of the login.</summary>
    public string UserId => Role == UserRole.Patient ? PatientId : StaffUserId;

    public static TenantOwner New(UserRole role) => new(role, EntityId.New(), EntityId.New(), EntityId.New(), EntityId.New());

    /// <summary>
    /// Someone as close to this owner as possible. A clinic has the same doctor and the same patient, and a doctor
    /// works at the same clinic. Only the id that decides who owns the record is different.
    /// </summary>
    public TenantOwner Stranger(TenantOwnedBy ownedBy) => (ownedBy, Role) switch
    {
        (_, UserRole.Patient) => this with { PatientId = EntityId.New() },
        (TenantOwnedBy.Login, _) => this with { StaffUserId = EntityId.New() },
        (_, UserRole.Doctor) => this with { StaffUserId = EntityId.New(), DoctorId = EntityId.New() },
        (_, UserRole.ClinicAdmin or UserRole.FrontDesk) => this with { StaffUserId = EntityId.New(), ClinicId = EntityId.New() },
        _ => throw new InvalidOperationException($"The role {Role} has no tenant."),
    };

    /// <summary>The id that decides who owns the record.</summary>
    public string OwningId(TenantOwnedBy ownedBy) => (ownedBy, Role) switch
    {
        (_, UserRole.Patient) => PatientId,
        (TenantOwnedBy.Login, _) => StaffUserId,
        (_, UserRole.Doctor) => DoctorId,
        (_, UserRole.ClinicAdmin or UserRole.FrontDesk) => ClinicId,
        _ => throw new InvalidOperationException($"The role {Role} has no tenant."),
    };
}

internal enum TenantOwnedBy
{
    /// <summary>A patient, doctor or clinic. The repository uses <c>TenantFilter</c>.</summary>
    Tenant,

    /// <summary>One person, such as a support ticket. The policy is <c>authenticated</c>, and the owner is <c>ICaller.Actor</c>.</summary>
    Login,
}

/// <summary>What another clinic, doctor or patient gets.</summary>
internal enum StrangerGets
{
    /// <summary>The request names a record, in the path or the body.</summary>
    NotFound,

    /// <summary>The request names no record, such as a list: only data of the caller.</summary>
    OnlyTheirOwn,
}

/// <param name="RecordId">The record that a stranger must not reach.</param>
/// <param name="Request">A valid request, without a login. It may have headers, a query and any body.</param>
/// <param name="Secrets">Other texts that only the owner may see, such as a name in the record.</param>
internal sealed record TenantAttempt(string RecordId, HttpRequestMessage Request, params string[] Secrets);

/// <param name="Operation">The operationId, which is the route name. One operation can have several cases.</param>
/// <param name="Stranger">What someone else gets.</param>
/// <param name="Arrange">
/// Saves a record of the first person, and creates the request that the second person sends for it. They are the same
/// when the owner calls. Otherwise the two share a doctor, clinic or patient, so save such a record only if it is missing.
/// </param>
internal sealed record TenantCase(
    string Operation,
    StrangerGets Stranger,
    Func<IMongoDatabase, TenantOwner, TenantOwner, Task<TenantAttempt>> Arrange)
{
    /// <summary>
    /// Only for an endpoint where the other roles of the policy never succeed, with the reason in a comment.
    /// Empty means every role.
    /// </summary>
    public IReadOnlyList<UserRole> OnlyRoles { get; init; } = [];
}

/// <summary>
/// Calls an endpoint as every role of its policy, first from another clinic, doctor or patient, and then as the
/// owner. The owner must succeed, or the 404 of the stranger proves nothing.
/// </summary>
internal static class TenantCheck
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static async Task RunAsync(ApiFactory api, TenantCase tenantCase)
    {
        using var client = api.CreateClient();
        var database = api.Services.GetRequiredService<IMongoDatabase>();
        var roles = EndpointAccess.RolesOf(api, tenantCase.Operation);
        Assert.Empty(tenantCase.OnlyRoles.Except(roles));
        foreach (var role in tenantCase.OnlyRoles.Count > 0 ? tenantCase.OnlyRoles : roles)
        {
            var about = $"{tenantCase.Operation} as {role}";
            await AsStranger(api, client, database, tenantCase, role, about);
            await AsOwner(api, client, database, tenantCase, role, about);
        }
    }

    private static async Task AsStranger(
        ApiFactory api, HttpClient client, IMongoDatabase database, TenantCase tenantCase, UserRole role, string about)
    {
        var ownedBy = EndpointAccess.OwnerOf(api, tenantCase.Operation);
        var owner = TenantOwner.New(role);
        var stranger = owner.Stranger(ownedBy);
        if (tenantCase.Stranger == StrangerGets.OnlyTheirOwn)
        {
            (await tenantCase.Arrange(database, stranger, stranger)).Request.Dispose();
        }

        var attempt = await tenantCase.Arrange(database, owner, stranger);
        using var request = attempt.Request;
        string[] ownerIds = [attempt.RecordId, owner.OwningId(ownedBy)];
        Assert.False(
            tenantCase.Stranger == StrangerGets.OnlyTheirOwn && await Names(request, attempt.RecordId),
            $"{about}: the request names the record, so a stranger must get NotFound.");

        var before = await RecordsWith(database, ownerIds);
        using var response = await SendAsync(api, client, tenantCase, stranger, request);
        var text = await response.Content.ReadAsStringAsync(Cancel);
        if (tenantCase.Stranger == StrangerGets.NotFound)
        {
            Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{about}: a stranger got {response.StatusCode}, not 404.");
        }
        else
        {
            Assert.True(response.IsSuccessStatusCode, $"{about}: a stranger got {response.StatusCode} for their own data.");
        }

        Assert.False(ownerIds.Concat(attempt.Secrets).Any(text.Contains), $"{about}: a stranger got data of the owner.");
        Assert.True(before.SequenceEqual(await RecordsWith(database, ownerIds)), $"{about}: a stranger changed data of the owner.");
    }

    private static async Task AsOwner(
        ApiFactory api, HttpClient client, IMongoDatabase database, TenantCase tenantCase, UserRole role, string about)
    {
        var owner = TenantOwner.New(role);
        var attempt = await tenantCase.Arrange(database, owner, owner);
        using var request = attempt.Request;
        string[] ownerIds = [attempt.RecordId, owner.OwningId(EndpointAccess.OwnerOf(api, tenantCase.Operation))];

        var before = await RecordsWith(database, ownerIds);
        using var response = await SendAsync(api, client, tenantCase, owner, request);

        Assert.True(response.IsSuccessStatusCode, $"{about}: the owner got {response.StatusCode}, so the case proves nothing.");
        if (request.Method != HttpMethod.Get)
        {
            Assert.False(before.SequenceEqual(await RecordsWith(database, ownerIds)), $"{about}: the owner changed nothing, so the case proves nothing.");
        }
        else if (tenantCase.Stranger == StrangerGets.OnlyTheirOwn)
        {
            var text = await response.Content.ReadAsStringAsync(Cancel);
            Assert.True(
                attempt.Secrets.Append(attempt.RecordId).Any(text.Contains),
                $"{about}: the owner did not get the record, so the case proves nothing.");
        }
    }

    private static async Task<bool> Names(HttpRequestMessage request, string recordId) =>
        request.RequestUri!.OriginalString.Contains(recordId, StringComparison.Ordinal)
        || (request.Content is { } content && (await content.ReadAsStringAsync(Cancel)).Contains(recordId, StringComparison.Ordinal));

    private static async Task<HttpResponseMessage> SendAsync(
        ApiFactory api, HttpClient client, TenantCase tenantCase, TenantOwner caller, HttpRequestMessage request)
    {
        Assert.True(
            EndpointAccess.Fits(api, tenantCase.Operation, request),
            $"{tenantCase.Operation}: {request.Method} {request.RequestUri} is another endpoint.");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TokenOf(api, caller));
        return await client.SendAsync(request, Cancel);
    }

    private static string TokenOf(ApiFactory api, TenantOwner caller)
    {
        using var scope = api.Services.CreateScope();
        var limits = caller.Role switch
        {
            UserRole.Doctor => StaffScope.OfDoctor(caller.DoctorId),
            UserRole.ClinicAdmin or UserRole.FrontDesk => StaffScope.OfClinic(caller.ClinicId),
            _ => null,
        };
        return scope.ServiceProvider.GetRequiredService<IAccessTokens>().Issue(caller.UserId, caller.Role, limits).Token;
    }

    /// <summary>Everything in the database that names one of the ids, also new audit records and events.</summary>
    private static async Task<List<string>> RecordsWith(IMongoDatabase database, string[] ids)
    {
        var records = new List<string>();
        foreach (var name in (await (await database.ListCollectionNamesAsync(cancellationToken: Cancel)).ToListAsync(Cancel)).Order())
        {
            var all = await database.GetCollection<BsonDocument>(name).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(Cancel);
            records.AddRange(all.Select(record => $"{name} {record.ToJson()}").Where(text => ids.Any(text.Contains)).Order(StringComparer.Ordinal));
        }

        return records;
    }
}
