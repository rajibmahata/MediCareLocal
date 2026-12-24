using System.Net.Http.Json;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Infrastructure.Privacy;
using MongoDB.Bson;
using MongoDB.Driver;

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
    public static readonly IReadOnlyList<TenantCase> All =
    [
        new("listConsents", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var consent = await SaveConsent(database, owner);

            // The answer has no id, so the version tells whose consent it is.
            return new TenantAttempt(consent.Id.ToString(), new HttpRequestMessage(HttpMethod.Get, "/api/v1/me/consents"), consent.NoticeVersion);
        }),

        // Staff cannot change their consent before CLINIC-01. That task removes OnlyRoles.
        new("setConsent", StrangerGets.NotFound, async (database, owner, _) =>
        {
            var consent = await SaveConsent(database, owner);
            var withdrawal = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/me/consents/{consent.Purpose}")
            {
                Content = JsonContent.Create(new { granted = false, noticeVersion = consent.NoticeVersion }),
            };
            return new TenantAttempt(consent.Id.ToString(), withdrawal);
        })
        {
            OnlyRoles = [UserRole.Patient],
        },
    ];

    /// <summary>Endpoints that need no case, each with the reason. Keep it short: every line is a place that nobody checks.</summary>
    public static readonly IReadOnlyDictionary<string, string> Exempt = new Dictionary<string, string>
    {
        ["logout"] = "It ends the session of the cookie, and names or returns no record.",
    };

    private static async Task<ConsentDocument> SaveConsent(IMongoDatabase database, TenantOwner owner)
    {
        var isPatient = owner.Role == UserRole.Patient;
        var now = DateTime.UtcNow;
        var consent = new ConsentDocument
        {
            Id = ObjectId.Parse(EntityId.New()),
            SubjectType = isPatient ? ConsentSubject.Patient : ConsentSubject.Staff,
            SubjectId = ObjectId.Parse(owner.UserId),
            Purpose = isPatient ? ConsentPurposes.WhatsappMessages : ConsentPurposes.StaffAccount,
            NoticeVersion = $"version-{EntityId.New()}",
            Locale = Locale.En,
            GrantedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };
        await database.GetCollection<ConsentDocument>(ConsentDocument.Collection)
            .InsertOneAsync(consent, cancellationToken: TestContext.Current.CancellationToken);
        return consent;
    }
}
