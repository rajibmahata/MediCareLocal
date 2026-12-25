using System.Net;
using System.Text.Json;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Infrastructure.Certificates;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Mongo.Migrations;
using MediCareLocal.Infrastructure.Privacy;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MediCareLocal.IntegrationTests.Admin;

/// <summary>QA-ADMIN-01: who waits for a decision, since when, and what stands in the way.</summary>
public sealed class ApprovalQueueTests(SharedDependencies shared) : IAsyncLifetime
{
    private static readonly DateTime Now = new(DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, DateTimeKind.Utc);

    private readonly AdminTestApi _api = new(shared);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private string Approver => _api.AdminToken(AdminPermissions.Approve);

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Queue_HasTheLongestWaitFirstAndMarksWhatIsOlderThan48Hours()
    {
        var fresh = await SaveClinic(Now.AddHours(-1));
        var justInTime = await SaveDoctor(Now.AddHours(-47));
        var late = await SaveClinic(Now.AddHours(-49));
        var oldest = await SaveDoctor(Now.AddDays(-9));
        foreach (var status in Enum.GetValues<ClinicStatus>().Where(status => status != ClinicStatus.Pending))
        {
            await SaveClinic(Now.AddDays(-20), status);
        }

        await SaveDoctor(Now.AddDays(-20), VerificationStatus.Verified);

        var queue = await Queue();

        var items = Items(queue);
        Assert.Equal([oldest, late, justInTime, fresh], items.Select(Id));
        Assert.Equal(["DOCTOR", "CLINIC", "DOCTOR", "CLINIC"], items.Select(item => item.GetProperty("type").GetString()));
        Assert.Equal([true, true, false, false], items.Select(item => item.GetProperty("overdue").GetBoolean()));
        Assert.Equal(Now.AddDays(-9), items[0].GetProperty("submittedAt").GetDateTime());
        Assert.Equal(JsonValueKind.Null, queue.GetProperty("nextCursor").ValueKind);
    }

    [Fact]
    public async Task Queue_InPages_ShowsEveryoneOnceAlsoWhenManyCameAtTheSameMoment()
    {
        var expected = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            expected.Add(await SaveClinic(Now.AddHours(-3)));
            expected.Add(await SaveDoctor(Now.AddHours(-3)));
        }

        expected.Add(await SaveClinic(Now.AddHours(-2)));
        var (seen, cursor, pages) = (new List<string>(), "", 0);
        do
        {
            var page = await Queue($"?limit=2{cursor}");
            seen.AddRange(Items(page).Select(Id));
            cursor = page.GetProperty("nextCursor").GetString() is { } next ? $"&cursor={Uri.EscapeDataString(next)}" : null;
            pages++;
        }
        while (cursor is not null);

        Assert.Equal(expected.Order(), seen.Order());
        Assert.Equal(expected[^1], seen[^1]);
        Assert.Equal(5, pages);
    }

    [Theory]
    [InlineData("?limit=0")]
    [InlineData("?limit=51")]
    [InlineData("?cursor=nonsense")]
    [InlineData("?cursor=99999999999999999999-65f0c0ffee65f0c0ffee65f0")]
    [InlineData("?cursor=9223372036854775807-65f0c0ffee65f0c0ffee65f0")]
    public Task Queue_WithAWrongPage_Is422(string query) =>
        _api.AssertError(HttpMethod.Get, $"/admin/queue{query}", Approver, body: null, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");

    [Fact]
    public async Task Queue_SaysWhichClinicCannotBeApprovedYet()
    {
        var notOpened = await SaveClinic(Now.AddHours(-5));
        await SaveOwner(notOpened, hasPassword: false, hasConsent: true);
        var notAccepted = await SaveClinic(Now.AddHours(-4));
        await SaveOwner(notAccepted, hasPassword: true, hasConsent: false);
        var ofAnother = await SaveClinic(Now.AddHours(-3));
        await SaveOwner(ofAnother, hasPassword: true, hasConsent: true, clinicId: EntityId.New());
        var ready = await SaveClinic(Now.AddHours(-2), pinDistanceKm: 14);
        await SaveOwner(ready, hasPassword: true, hasConsent: true);

        var items = Items(await Queue());

        Assert.Equal([notOpened, notAccepted, ofAnother, ready], items.Select(Id));
        Assert.All(items.Take(3), item => Assert.Equal(["OWNER_NOT_CONFIRMED"], Texts(item, "blockers")));
        Assert.Empty(Texts(items[3], "blockers"));
        Assert.Equal(["PIN_CENTRE_UNKNOWN"], Texts(items[0], "warnings"));
        Assert.Equal(["MAP_PIN_FAR"], Texts(items[3], "warnings"));

        // The queue and the decision never disagree.
        foreach (var item in items)
        {
            using var decision = await _api.Send(HttpMethod.Post, $"/admin/clinics/{Id(item)}/decision", Approver, new { action = "APPROVE" });
            Assert.Equal(Texts(item, "blockers").Length == 0 ? HttpStatusCode.OK : HttpStatusCode.Conflict, decision.StatusCode);
            var review = await _api.Read(HttpMethod.Get, $"/admin/clinics/{Id(item)}", Approver);
            Assert.Equal(Texts(item, "blockers").Length == 0, review.GetProperty("ownerConfirmed").GetBoolean());
        }

        Assert.Equal(3, Items(await Queue()).Length);
    }

    [Fact]
    public async Task Queue_SaysWhichDoctorCannotBeVerifiedYet()
    {
        var nothing = await SaveDoctor(Now.AddHours(-5));
        var noCertificate = await SaveDoctor(Now.AddHours(-4));
        await SaveLogin(noCertificate, hasPassword: true, hasConsent: true);
        var oldCertificate = await SaveDoctor(Now.AddHours(-3));
        await SaveLogin(oldCertificate, hasPassword: true, hasConsent: true);
        await SaveCertificate(oldCertificate, deleteAfter: Now.AddMinutes(-1));
        var noConsent = await SaveDoctor(Now.AddHours(-2));
        await SaveLogin(noConsent, hasPassword: true, hasConsent: false);
        await SaveCertificate(noConsent, deleteAfter: null);
        var ready = await SaveDoctor(Now.AddHours(-1));
        await SaveLogin(ready, hasPassword: true, hasConsent: true);
        await SaveCertificate(ready, deleteAfter: null);

        var items = Items(await Queue());

        Assert.Equal([nothing, noCertificate, oldCertificate, noConsent, ready], items.Select(Id));
        Assert.Equal(["DOCTOR_NOT_CONFIRMED", "CERTIFICATE_MISSING"], Texts(items[0], "blockers"));
        Assert.Equal(["CERTIFICATE_MISSING"], Texts(items[1], "blockers"));
        Assert.Equal(["CERTIFICATE_MISSING"], Texts(items[2], "blockers"));
        Assert.Equal(["DOCTOR_NOT_CONFIRMED"], Texts(items[3], "blockers"));
        Assert.Empty(Texts(items[4], "blockers"));
        Assert.All(items, item => Assert.Empty(Texts(item, "warnings")));
    }

    [Fact]
    public async Task Queue_AfterAConsentWasWithdrawnAndGivenAgain_IsNotBlocked()
    {
        var clinic = await SaveClinic(Now.AddHours(-5));
        var owner = await SaveOwner(clinic, hasPassword: true, hasConsent: true);
        await _api.Database.GetCollection<BsonDocument>("consents").UpdateManyAsync(
            FilterDefinition<BsonDocument>.Empty, Builders<BsonDocument>.Update.Set("withdrawnAt", Now), cancellationToken: Cancel);
        Assert.Single(Texts(Assert.Single(Items(await Queue())), "blockers"));

        await SaveConsent(owner);

        Assert.Empty(Texts(Assert.Single(Items(await Queue())), "blockers"));
    }

    [Fact]
    public async Task Wait_StartsAgainWhenARejectedClinicComesBack()
    {
        var id = await SaveClinic(Now.AddDays(-9));
        await _api.Read(HttpMethod.Post, $"/admin/clinics/{id}/decision", Approver, new { action = "REJECT", reason = "Wrong address" });
        Assert.Empty(Items(await Queue()));

        await _api.Read(HttpMethod.Post, "/clinic/resubmit", _api.Token(UserRole.ClinicAdmin, StaffScope.OfClinic(id)));

        var item = Assert.Single(Items(await Queue()));
        Assert.InRange(item.GetProperty("submittedAt").GetDateTime(), Now.AddMinutes(-1), Now.AddMinutes(5));
        Assert.False(item.GetProperty("overdue").GetBoolean());
    }

    [Fact]
    public async Task Migration_GivesOlderClinicsAndDoctorsTheTimeOfTheirRegistration()
    {
        var clinic = await SaveClinic(submittedAt: null, createdAt: Now.AddDays(-3));
        var doctor = await SaveDoctor(submittedAt: null, createdAt: Now.AddDays(-2));
        var known = await SaveClinic(Now.AddDays(-1), createdAt: Now.AddDays(-8));

        await new ApprovalQueueIndexes().RunAsync(_api.Database, Cancel);

        var items = Items(await Queue());
        Assert.Equal([clinic, doctor, known], items.Select(Id));
        Assert.Equal(Now.AddDays(-3), items[0].GetProperty("submittedAt").GetDateTime());
    }

    // The migration of the doctors makes their collection again, so an index that came before it would be gone.
    [Theory]
    [InlineData("clinics", "status_1_submittedAt_1__id_1")]
    [InlineData("doctors", "verificationStatus_1_submittedAt_1__id_1")]
    public async Task Queue_HasAnIndexAfterTheStart(string collection, string name)
    {
        await Queue();

        using var indexes = await _api.Database.GetCollection<BsonDocument>(collection).Indexes.ListAsync(Cancel);

        Assert.Contains(await indexes.ToListAsync(Cancel), index => index["name"] == name);
    }

    [Fact]
    public async Task Queue_AndReview_AreOnlyForAdminsWhoMayApprove()
    {
        var id = await SaveClinic(Now);

        await _api.AssertRefusesOthersThan(AdminPermissions.Approve, HttpMethod.Get, "/admin/queue");
        await _api.AssertRefusesOthersThan(AdminPermissions.Approve, HttpMethod.Get, $"/admin/clinics/{id}");
        Assert.Single(Items(await _api.Read(HttpMethod.Get, "/admin/queue", _api.Token(UserRole.RootAdmin, StaffScope.Platform))));
    }

    [Fact]
    public async Task ReviewClinic_ShowsTheDetailsAndOnlyAKnownClinic()
    {
        var id = await SaveClinic(Now, pinDistanceKm: 14);

        var review = await _api.Read(HttpMethod.Get, $"/admin/clinics/{id}", Approver);

        var clinic = review.GetProperty("clinic");
        Assert.Equal((id, "700091", 14), (Id(clinic), clinic.GetProperty("pinCode").GetString(), clinic.GetProperty("pinDistanceKm").GetDouble()));
        Assert.False(review.GetProperty("ownerConfirmed").GetBoolean());
        foreach (var unknown in new[] { EntityId.New(), "nonsense" })
        {
            await _api.AssertError(HttpMethod.Get, $"/admin/clinics/{unknown}", Approver, body: null, HttpStatusCode.NotFound, "NOT_FOUND");
        }
    }

    private static JsonElement[] Items(JsonElement queue) => [.. queue.GetProperty("items").EnumerateArray()];

    private static string Id(JsonElement item) => item.GetProperty("id").GetString()!;

    private static string[] Texts(JsonElement item, string name) => [.. item.GetProperty(name).EnumerateArray().Select(text => text.GetString()!)];

    private Task<JsonElement> Queue(string query = "") => _api.Read(HttpMethod.Get, $"/admin/queue{query}", Approver);

    private async Task<string> SaveClinic(
        DateTime? submittedAt, ClinicStatus status = ClinicStatus.Pending, double? pinDistanceKm = null, DateTime? createdAt = null)
    {
        var id = EntityId.New();
        await Save(ClinicDocument.Collection, new ClinicDocument
        {
            Id = ObjectId.Parse(id),
            Name = $"Clinic {id}",
            Slug = id,
            Email = $"{id}@example.com",
            Phone = "+916000000001",
            Address = new ClinicAddress("1 Example Road", null, "Kolkata", "Kolkata", "West Bengal"),
            PinCode = "700091",
            Location = GeoJson.Point(GeoJson.Geographic(88.41, 22.58)),
            PinDistanceKm = pinDistanceKm,
            ServiceRadiusKm = 5,
            OpeningHours = [],
            Languages = [],
            Facilities = [],
            Status = status,
            SubmittedAt = submittedAt,
            CreatedAt = createdAt ?? Now.AddDays(-30),
            UpdatedAt = Now,
        });
        return id;
    }

    private async Task<string> SaveDoctor(
        DateTime? submittedAt, VerificationStatus status = VerificationStatus.Pending, DateTime? createdAt = null)
    {
        var id = EntityId.New();
        await Save(DoctorDocument.Collection, new DoctorDocument
        {
            Id = ObjectId.Parse(id),
            Name = $"Doctor {id}",
            Slug = id,
            CategoryId = ObjectId.Parse(EntityId.New()),
            Qualification = "MBBS",
            ExperienceYears = 5,
            RegistrationNumber = id,
            RegistrationCouncil = "WBMC",
            RegistrationKey = id,
            Education = [],
            Awards = [],
            Links = [],
            Languages = [],
            VerificationStatus = status,
            SubmittedAt = submittedAt,
            CreatedAt = createdAt ?? Now.AddDays(-30),
            UpdatedAt = Now,
        });
        return id;
    }

    private Task<string> SaveOwner(string savedClinicId, bool hasPassword, bool hasConsent, string? clinicId = null) =>
        SaveStaff($"{savedClinicId}@example.com", "CLINIC_ADMIN", ("clinicId", clinicId ?? savedClinicId), hasPassword, hasConsent);

    private Task<string> SaveLogin(string doctorId, bool hasPassword, bool hasConsent) =>
        SaveStaff($"{doctorId}@example.com", "DOCTOR", ("doctorId", doctorId), hasPassword, hasConsent);

    private async Task<string> SaveStaff(string email, string role, (string Name, string Id) scope, bool hasPassword, bool hasConsent)
    {
        var id = EntityId.New();
        await Save("staffUsers", new BsonDocument
        {
            ["_id"] = ObjectId.Parse(id),
            ["email"] = email,
            ["passwordHash"] = hasPassword ? "a hash" : BsonNull.Value,
            ["role"] = role,
            [scope.Name] = ObjectId.Parse(scope.Id),
            ["permissions"] = new BsonArray(),
            ["status"] = "ACTIVE",
            ["createdAt"] = Now,
            ["updatedAt"] = Now,
        });
        if (hasConsent)
        {
            await SaveConsent(id);
        }

        return id;
    }

    private Task SaveConsent(string staffUserId) => Save(ConsentDocument.Collection, new ConsentDocument
    {
        Id = ObjectId.Parse(EntityId.New()),
        SubjectType = ConsentSubject.Staff,
        SubjectId = ObjectId.Parse(staffUserId),
        Purpose = ConsentPurposes.StaffAccount,
        NoticeVersion = ConsentNotices.CurrentVersion,
        Locale = Locale.En,
        GrantedAt = Now,
        CreatedAt = Now,
        UpdatedAt = Now,
    });

    private Task SaveCertificate(string doctorId, DateTime? deleteAfter) => Save(CertificateDocument.Collection, new CertificateDocument
    {
        Id = ObjectId.Parse(EntityId.New()),
        DoctorId = ObjectId.Parse(doctorId),
        StorageKey = EntityId.New(),
        ContentType = "image/png",
        Sha256 = "x",
        UploadedAt = Now,
        DeleteAfter = deleteAfter,
        CreatedAt = Now,
        UpdatedAt = Now,
    });

    private Task Save<T>(string collection, T document) =>
        _api.Database.GetCollection<T>(collection).InsertOneAsync(document, cancellationToken: Cancel);
}
