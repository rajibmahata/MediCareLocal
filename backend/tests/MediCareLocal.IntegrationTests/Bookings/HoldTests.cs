using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Schedules;
using MediCareLocal.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MediCareLocal.IntegrationTests.Bookings;

/// <summary>QA-BOOK-02, through HTTP and with the real database. No worker runs, except where a test starts one round of it.</summary>
public sealed class HoldTests : IAsyncLifetime
{
    private const string DeviceCookie = "cm_device";

    private readonly ApiFactory _api;
    private readonly ServiceProvider _worker;
    private readonly ObjectId _clinicId = ObjectId.Parse(EntityId.New());
    private readonly ObjectId _doctorId = ObjectId.Parse(EntityId.New());
    private HttpClient _client = null!;
    private IMongoDatabase _database = null!;
    private int _slotsMade;

    public HoldTests(SharedDependencies shared)
    {
        var settings = shared.Settings;
        settings["Mongo:Database"] = $"test-{Guid.NewGuid():N}";
        settings["RateLimits:hold:Requests"] = "10000";
        _api = new ApiFactory(settings);
        _worker = new ServiceCollection()
            .AddLogging(logging => logging.ClearProviders())
            .AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .AddWorkerUseCases()
            .AddScoped<ICaller, TestDatabase.TestCaller>()
            .BuildServiceProvider(validateScopes: true);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        // Every request is a new person, unless the test sends the cookie.
        _client = _api.CreateClient(new() { HandleCookies = false });
        _database = _api.Services.GetRequiredService<IMongoDatabase>();
        await SaveListing();
    }

    public async ValueTask DisposeAsync()
    {
        await _database.Client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName, CancellationToken.None);
        _client.Dispose();
        await _worker.DisposeAsync();
        await _api.DisposeAsync();
    }

    [Fact]
    public async Task Hold_AFreeSlot_KeepsItForFiveMinutesAndStoresOnlyHashes()
    {
        var slotId = await SaveSlot();
        var before = DateTime.UtcNow;

        using var response = await Hold(slotId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var hold = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        var token = hold.GetProperty("holdToken").GetString()!;
        Assert.Equal(slotId, hold.GetProperty("slotId").GetString());
        Assert.Equal(43, token.Length);
        Assert.InRange(hold.GetProperty("serverTime").GetDateTime(), before.AddSeconds(-1), DateTime.UtcNow.AddSeconds(1));
        Assert.Equal(TimeSpan.FromMinutes(5), hold.GetProperty("expiresAt").GetDateTime() - hold.GetProperty("serverTime").GetDateTime());

        var slot = await Slot(slotId);
        Assert.Equal("HELD", slot["status"].AsString);
        var stored = (await All("slots")).Concat(await All("holdOwners")).Concat(await All("auditLogs")).ToJson();
        Assert.DoesNotContain(token, stored, StringComparison.Ordinal);
        Assert.DoesNotContain(DeviceOf(response), stored, StringComparison.Ordinal);
        Assert.Contains(await All("auditLogs"), entry => entry["action"] == "SLOT_HELD" && entry["entityId"].ToString() == slotId);
    }

    [Fact]
    public async Task Hold_SetsADeviceCookieThatNoScriptReadsAndThatEndsWithTheHold()
    {
        using var response = await Hold(await SaveSlot());

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{DeviceCookie}=", cookie, StringComparison.Ordinal);
        foreach (var part in new[] { "max-age=300", "path=/api/v1/slots", "secure", "samesite=strict", "httponly" })
        {
            Assert.Contains(part, cookie, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Hold_WhenFiftyRequestsAtOnce_OnlyOneSucceeds()
    {
        for (var round = 0; round < 20; round++)
        {
            var slotId = await SaveSlot();
            var start = new TaskCompletionSource();
            var requests = Enumerable.Range(0, 50).Select(async _ =>
            {
                await start.Task;
                return await Hold(slotId);
            }).ToArray();
            start.SetResult();
            var answers = await Task.WhenAll(requests);

            var winner = Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
            foreach (var loser in answers.Where(answer => answer != winner))
            {
                await ApiErrorTests.ReadError(loser, HttpStatusCode.Conflict, "SLOT_UNAVAILABLE");
            }

            // The losers keep nothing, so they can take another time at once.
            Assert.Equal(round + 1, (await All("holdOwners")).Count);
        }
    }

    [Fact]
    public async Task Hold_ThatHasExpired_IsTakenByAnotherPersonWithoutTheSweeper()
    {
        var slotId = await SaveSlot();
        var first = await HoldToken(slotId);
        await Expire(slotId);

        var second = await HoldToken(slotId);

        Assert.NotEqual(first, second);
        using var late = await Release(slotId, first);
        Assert.Equal(HttpStatusCode.NoContent, late.StatusCode);
        Assert.Equal("HELD", (await Slot(slotId))["status"].AsString);
    }

    [Fact]
    public async Task Hold_ThatHasExpired_WhenManyWantIt_GoesToOne()
    {
        var slotId = await SaveSlot();
        await HoldToken(slotId);
        await Expire(slotId);

        var answers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Hold(slotId)));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
    }

    [Fact]
    public async Task Hold_ASecondSlotFromTheSameDevice_IsRefusedUntilTheFirstEnds()
    {
        var (first, second) = (await SaveSlot(), await SaveSlot());
        using var held = await Hold(first);
        var device = DeviceOf(held);

        using var refused = await Hold(second, device);

        await ApiErrorTests.ReadError(refused, HttpStatusCode.Conflict, "HOLD_LIMIT_REACHED");
        Assert.Equal("OPEN", (await Slot(second))["status"].AsString);
        await Expire(first);
        using var allowed = await Hold(second, device);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Hold_ByOneDeviceOfManySlotsAtOnce_GivesOne()
    {
        for (var round = 0; round < 10; round++)
        {
            var slots = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => SaveSlot()));

            var answers = await Task.WhenAll(slots.Select(slot => Hold(slot, $"device-{round}")));

            Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
            Assert.Equal(9, answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict));
        }

        Assert.Equal(10, (await All("slots")).Count(slot => slot["status"] == "HELD"));
    }

    [Fact]
    public async Task Hold_ByOnePatientOnTwoDevices_IsRefused()
    {
        var patient = Token(UserRole.Patient, await SavePatient(PatientStatus.Active));
        using var held = await Hold(await SaveSlot(), "phone", patient);

        using var refused = await Hold(await SaveSlot(), "laptop", patient);

        Assert.Equal(HttpStatusCode.OK, held.StatusCode);
        await ApiErrorTests.ReadError(refused, HttpStatusCode.Conflict, "HOLD_LIMIT_REACHED");
    }

    [Theory]
    [InlineData(PatientStatus.Closed)]
    [InlineData(PatientStatus.Erased)]
    public async Task Hold_ByAPatientWhoIsNotActive_IsRefused(PatientStatus status)
    {
        var slotId = await SaveSlot();

        using var refused = await Hold(slotId, token: Token(UserRole.Patient, await SavePatient(status)));

        await ApiErrorTests.ReadError(refused, HttpStatusCode.Forbidden, "FORBIDDEN");
        Assert.Equal("OPEN", (await Slot(slotId))["status"].AsString);
        Assert.Empty(await All("holdOwners"));
    }

    [Theory]
    [InlineData("doctors", "verificationStatus", "PENDING")]
    [InlineData("doctors", "verificationStatus", "SUSPENDED")]
    [InlineData("clinics", "status", "SUSPENDED")]
    [InlineData("affiliations", "status", "ENDED")]
    [InlineData("slots", "status", "BOOKED")]
    [InlineData("slots", "status", "BLOCKED")]
    public async Task Hold_ASlotThatThePublicMayNotBook_IsRefused(string collection, string field, string value)
    {
        var slotId = await SaveSlot();
        await Set(collection, FilterDefinition<BsonDocument>.Empty, Builders<BsonDocument>.Update.Set(field, value));
        var before = await Slot(slotId);

        using var refused = await Hold(slotId);

        await ApiErrorTests.ReadError(refused, HttpStatusCode.Conflict, "SLOT_UNAVAILABLE");
        Assert.Equal(before, await Slot(slotId));
        Assert.Empty(await All("holdOwners"));
    }

    [Fact]
    public async Task Hold_ASlotThatHasStartedOrDoesNotExist_IsRefused()
    {
        var started = await SaveSlot(startsIn: TimeSpan.FromSeconds(-1));

        foreach (var slotId in new[] { started, EntityId.New(), "nonsense" })
        {
            using var refused = await Hold(slotId);
            await ApiErrorTests.ReadError(refused, HttpStatusCode.Conflict, "SLOT_UNAVAILABLE");
        }
    }

    [Fact]
    public async Task Release_FreesTheSlotAndThePersonAtOnce_AlsoTwice()
    {
        var slotId = await SaveSlot();
        using var held = await Hold(slotId);
        var token = await TokenOf(held);

        using var released = await Release(slotId, token);
        using var again = await Release(slotId, token);

        Assert.Equal(HttpStatusCode.NoContent, released.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        var slot = await Slot(slotId);
        Assert.Equal("OPEN", slot["status"].AsString);
        Assert.False(slot.Contains("holdTokenHash"));
        Assert.False(slot.Contains("holdExpiresAt"));
        Assert.Single(await All("auditLogs"), entry => entry["action"] == "HOLD_RELEASED" && entry["entityId"].ToString() == slotId);
        using var next = await Hold(await SaveSlot(), DeviceOf(held));
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
    }

    [Fact]
    public async Task Release_WithAWrongTokenOrAnotherSlot_ChangesNothing()
    {
        var (slotId, other) = (await SaveSlot(), await SaveSlot());
        var token = await HoldToken(slotId);
        await HoldToken(other);

        using var wrongToken = await Release(slotId, "wrong");
        using var wrongSlot = await Release(other, token);

        Assert.Equal(HttpStatusCode.NoContent, wrongToken.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, wrongSlot.StatusCode);
        Assert.All(await All("slots"), slot => Assert.Equal("HELD", slot["status"].AsString));
        Assert.Equal(2, (await All("holdOwners")).Count);
    }

    [Fact]
    public async Task Release_AfterTheSlotWasBooked_LeavesTheBooking()
    {
        var slotId = await SaveSlot();
        var token = await HoldToken(slotId);
        await SetSlot(slotId, Builders<BsonDocument>.Update.Set("status", "BOOKED"));

        using var released = await Release(slotId, token);

        Assert.Equal(HttpStatusCode.NoContent, released.StatusCode);
        Assert.Equal("BOOKED", (await Slot(slotId))["status"].AsString);
        Assert.DoesNotContain(await All("auditLogs"), entry => entry["action"] == "HOLD_RELEASED");
        Assert.Empty(await All("holdOwners"));
    }

    [Fact]
    public async Task Release_WithoutAToken_IsRefused()
    {
        using var response = await _client.DeleteAsync(new Uri($"/api/v1/slots/{await SaveSlot()}/hold", UriKind.Relative), Cancel);

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Sweeper_OpensExpiredHoldsOnly_AlsoFourAtOnce()
    {
        var (expired, held, booked) = (await SaveSlot(), await SaveSlot(), await SaveSlot());
        foreach (var slotId in new[] { expired, held, booked })
        {
            await HoldToken(slotId);
        }

        await Expire(expired);
        await Expire(booked);
        await SetSlot(booked, Builders<BsonDocument>.Update.Set("status", "BOOKED"));

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Sweep()));

        var slot = await Slot(expired);
        Assert.Equal("OPEN", slot["status"].AsString);
        Assert.False(slot.Contains("holdTokenHash"));
        Assert.False(slot.Contains("holdExpiresAt"));
        Assert.Equal("HELD", (await Slot(held))["status"].AsString);
        Assert.Equal("BOOKED", (await Slot(booked))["status"].AsString);
        Assert.Single(await All("auditLogs"), entry => entry["action"] == "HOLD_EXPIRED");
    }

    [Fact]
    public async Task Sweeper_WithMoreThanOneBatch_OpensThemAll()
    {
        var many = FreeExpiredHoldsHandler.MostAtOnce + 1;
        for (var i = 0; i < many; i++)
        {
            await SaveSlot();
        }

        await Set("slots", FilterDefinition<BsonDocument>.Empty, Builders<BsonDocument>.Update
            .Set("status", "HELD").Set("holdTokenHash", "x").Set("holdExpiresAt", DateTime.UtcNow.AddMinutes(-1)));

        await Sweep();

        Assert.All(await All("slots"), slot => Assert.Equal("OPEN", slot["status"].AsString));
        Assert.Equal(many, (await All("auditLogs")).Count(entry => entry["action"] == "HOLD_EXPIRED"));
    }

    [Fact]
    public async Task Hold_OverTheRateLimit_Is429()
    {
        await using var api = _api.WithWebHostBuilder(host => host.UseSetting("RateLimits:hold:Requests", "2"));
        using var client = api.CreateClient();
        for (var i = 0; i < 2; i++)
        {
            using var allowed = await client.PostAsync(new Uri("/api/v1/slots/x/hold", UriKind.Relative), content: null, Cancel);
            Assert.Equal(HttpStatusCode.Conflict, allowed.StatusCode);
        }

        using var refused = await client.PostAsync(new Uri("/api/v1/slots/x/hold", UriKind.Relative), content: null, Cancel);

        await ApiErrorTests.ReadError(refused, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
    }

    [Fact]
    public async Task Hold_AfterAnAdminChangedTheHoldTime_UsesIt()
    {
        // The same request as from the settings screen.
        using var change = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/admin/settings") { Content = JsonContent.Create(new { holdMinutes = 3 }) };
        change.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            _api.Services.GetRequiredService<IAccessTokens>()
                .Issue(EntityId.New(), UserRole.Admin, StaffScope.OfAdmin([AdminPermissions.Settings])).Token);
        using var changed = await _client.SendAsync(change, Cancel);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);

        using var response = await _client.PostAsync(new Uri($"/api/v1/slots/{await SaveSlot()}/hold", UriKind.Relative), content: null, Cancel);

        var hold = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal(TimeSpan.FromMinutes(3), hold.GetProperty("expiresAt").GetDateTime() - hold.GetProperty("serverTime").GetDateTime());
    }

    [Fact]
    public async Task Database_DeletesOldOwnersButNeverSlots()
    {
        Assert.Contains(await Indexes("holdOwners"), index => index.Contains("expireAfterSeconds"));
        Assert.DoesNotContain(await Indexes("slots"), index => index.Contains("expireAfterSeconds"));
    }

    private async Task<List<BsonDocument>> Indexes(string collection)
    {
        using var indexes = await _database.GetCollection<BsonDocument>(collection).Indexes.ListAsync(Cancel);
        return await indexes.ToListAsync(Cancel);
    }

    private static string DeviceOf(HttpResponseMessage response) =>
        Assert.Single(response.Headers.GetValues("Set-Cookie")).Split(';')[0][(DeviceCookie.Length + 1)..];

    private static async Task<string> TokenOf(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("holdToken").GetString()!;
    }

    private async Task<string> HoldToken(string slotId)
    {
        using var response = await Hold(slotId);
        return await TokenOf(response);
    }

    private async Task<HttpResponseMessage> Hold(string slotId, string? device = null, string? token = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/slots/{slotId}/hold");
        if (device is not null)
        {
            request.Headers.Add("Cookie", $"{DeviceCookie}={device}");
        }

        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(request, Cancel);
    }

    private async Task<HttpResponseMessage> Release(string slotId, string holdToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/slots/{slotId}/hold");
        request.Headers.Add("X-Hold-Token", holdToken);
        return await _client.SendAsync(request, Cancel);
    }

    /// <summary>One round of the worker.</summary>
    private async Task Sweep()
    {
        using var sweeper = ActivatorUtilities.CreateInstance<HoldSweeper>(_worker);
        await sweeper.SweepAsync(Cancel);
    }

    /// <summary>As if five minutes have passed.</summary>
    private async Task Expire(string slotId)
    {
        var past = DateTime.UtcNow.AddSeconds(-1);
        await SetSlot(slotId, Builders<BsonDocument>.Update.Set("holdExpiresAt", past));
        await Set("holdOwners", new BsonDocument("slotId", ObjectId.Parse(slotId)), Builders<BsonDocument>.Update.Set("expiresAt", past));
    }

    private Task SetSlot(string slotId, UpdateDefinition<BsonDocument> change) =>
        Set("slots", new BsonDocument("_id", ObjectId.Parse(slotId)), change);

    private Task Set(string collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> change) =>
        _database.GetCollection<BsonDocument>(collection).UpdateManyAsync(filter, change, cancellationToken: Cancel);

    private async Task<BsonDocument> Slot(string slotId) =>
        (await All("slots")).Single(slot => slot["_id"].ToString() == slotId);

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(Cancel);

    private string Token(UserRole role, string id) => _api.Services.GetRequiredService<IAccessTokens>().Issue(id, role).Token;

    private async Task<string> SaveSlot(TimeSpan? startsIn = null)
    {
        // Each at its own time, because a doctor has one slot at a time.
        var start = DateTime.UtcNow + (startsIn ?? TimeSpan.FromDays(1) + TimeSpan.FromMinutes(15 * Interlocked.Increment(ref _slotsMade)));
        var id = EntityId.New();
        await _database.GetCollection<SlotDocument>(SlotDocument.Collection).InsertOneAsync(
            new SlotDocument
            {
                Id = ObjectId.Parse(id),
                SessionId = ObjectId.Parse(EntityId.New()),
                ClinicId = _clinicId,
                DoctorId = _doctorId,
                ServiceDate = "2027-01-31",
                StartAt = start,
                EndAt = start.AddMinutes(15),
                Status = SlotStatus.Open,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            },
            cancellationToken: Cancel);
        return id;
    }

    private async Task<string> SavePatient(PatientStatus status)
    {
        var id = EntityId.New();
        await _database.GetCollection<PatientDocument>(PatientDocument.Collection).InsertOneAsync(
            new PatientDocument
            {
                Id = ObjectId.Parse(id),
                Name = "Meena Das",
                Email = "meena@example.com",
                Phone = "+916000000002",
                PhoneVerifiedAt = DateTime.UtcNow,
                Locale = Locale.En,
                AdultConfirmedAt = DateTime.UtcNow,
                Status = status,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            },
            cancellationToken: Cancel);
        return id;
    }

    /// <summary>A verified doctor who works at an active clinic.</summary>
    private async Task SaveListing()
    {
        var now = DateTime.UtcNow;
        await _database.GetCollection<DoctorDocument>(DoctorDocument.Collection).InsertOneAsync(
            new DoctorDocument
            {
                Id = _doctorId,
                Name = "Dr Asha Sen",
                Slug = "dr-asha-sen",
                CategoryId = ObjectId.Parse(EntityId.New()),
                Qualification = "MBBS",
                ExperienceYears = 5,
                RegistrationNumber = "12345",
                RegistrationCouncil = "WBMC",
                RegistrationKey = "WBMC:12345",
                Education = [],
                Awards = [],
                Links = [],
                Languages = [],
                VerificationStatus = VerificationStatus.Verified,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: Cancel);
        await _database.GetCollection<ClinicDocument>(ClinicDocument.Collection).InsertOneAsync(
            new ClinicDocument
            {
                Id = _clinicId,
                Name = "First Clinic",
                Slug = "first-clinic",
                Email = "clinic@example.com",
                Phone = "+916000000001",
                Address = new ClinicAddress("1 Example Road", null, "Kolkata", "Kolkata", "West Bengal"),
                PinCode = "700091",
                Location = GeoJson.Point(GeoJson.Geographic(88.41, 22.58)),
                ServiceRadiusKm = 5,
                OpeningHours = [],
                Languages = [],
                Facilities = [],
                Status = ClinicStatus.Active,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: Cancel);
        await _database.GetCollection<AffiliationDocument>(AffiliationDocument.Collection).InsertOneAsync(
            new AffiliationDocument
            {
                Id = ObjectId.Parse(EntityId.New()),
                ClinicId = _clinicId,
                DoctorId = _doctorId,
                Status = AffiliationStatus.Active,
                RequestedBy = ObjectId.Parse(EntityId.New()),
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: Cancel);
    }
}
