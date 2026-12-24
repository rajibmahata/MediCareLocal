using System.Net.Http.Json;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Privacy;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GeoJsonObjectModel;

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

        // The front desk and the admins have no consent of their own, and DOC-02 adds the doctors.
        new("setConsent", StrangerGets.NotFound, async (database, owner, caller) =>
        {
            await SaveClinicAdmin(database, owner);
            await SaveClinicAdmin(database, caller);
            var consent = await SaveConsent(database, owner);
            var withdrawal = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/me/consents/{consent.Purpose}")
            {
                Content = JsonContent.Create(new { granted = false, noticeVersion = consent.NoticeVersion }),
            };
            return new TenantAttempt(consent.Id.ToString(), withdrawal);
        })
        {
            OnlyRoles = [UserRole.Patient, UserRole.ClinicAdmin],
        },

        new("getOwnClinic", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var clinic = await SaveClinic(database, owner);
            return new TenantAttempt(owner.ClinicId, new HttpRequestMessage(HttpMethod.Get, "/api/v1/clinic"), clinic.Name);
        }),

        new("updateOwnClinic", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var clinic = await SaveClinic(database, owner);
            var change = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/clinic") { Content = JsonContent.Create(new { serviceRadiusKm = 9 }) };
            return new TenantAttempt(owner.ClinicId, change, clinic.Name);
        }),

        new("resubmitClinic", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var clinic = await SaveClinic(database, owner);
            return new TenantAttempt(owner.ClinicId, new HttpRequestMessage(HttpMethod.Post, "/api/v1/clinic/resubmit"), clinic.Name);
        }),

        new("inviteFrontDesk", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            await SaveClinic(database, owner, ClinicStatus.Active);
            var invitation = new HttpRequestMessage(HttpMethod.Post, "/api/v1/clinic/staff")
            {
                Content = JsonContent.Create(new { email = $"{EntityId.New()}@example.com" }),
            };
            return new TenantAttempt(owner.ClinicId, invitation);
        }),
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

    private static async Task SaveClinicAdmin(IMongoDatabase database, TenantOwner owner)
    {
        if (owner.Role != UserRole.ClinicAdmin)
        {
            return;
        }

        await SaveClinic(database, owner);
        var staff = database.GetCollection<StaffUserDocument>(StaffUserDocument.Collection);
        var id = ObjectId.Parse(owner.StaffUserId);
        if (!await staff.Find(user => user.Id == id).AnyAsync(TestContext.Current.CancellationToken))
        {
            await staff.InsertOneAsync(
                new StaffUserDocument
                {
                    Id = id,
                    Email = $"{owner.StaffUserId}@example.com",
                    Role = owner.Role,
                    ClinicId = ObjectId.Parse(owner.ClinicId),
                    Permissions = [],
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                },
                cancellationToken: TestContext.Current.CancellationToken);
        }
    }

    private static async Task<ClinicDocument> SaveClinic(
        IMongoDatabase database, TenantOwner owner, ClinicStatus status = ClinicStatus.Rejected)
    {
        var clinics = database.GetCollection<ClinicDocument>(ClinicDocument.Collection);
        var id = ObjectId.Parse(owner.ClinicId);
        if (await clinics.Find(stored => stored.Id == id).FirstOrDefaultAsync(TestContext.Current.CancellationToken) is { } there)
        {
            return there;
        }

        var name = $"Clinic {EntityId.New()}";
        var clinic = new ClinicDocument
        {
            Id = id,
            Name = name,
            Slug = name,
            Email = $"{owner.ClinicId}@example.com",
            Phone = "+916000000001",
            Address = new ClinicAddress("1 Example Road", null, "Kolkata", "Kolkata", "West Bengal"),
            PinCode = "700091",
            Location = GeoJson.Point(GeoJson.Geographic(88.41, 22.58)),
            ServiceRadiusKm = 5,
            OpeningHours = [],
            Languages = [],
            Facilities = [],
            Status = status,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        await clinics.InsertOneAsync(clinic, cancellationToken: TestContext.Current.CancellationToken);
        return clinic;
    }
}
