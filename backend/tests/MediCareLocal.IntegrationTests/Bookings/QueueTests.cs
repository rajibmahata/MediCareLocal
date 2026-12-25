using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Domain.Schedules;
using MediCareLocal.Infrastructure;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Bookings;
using MediCareLocal.Infrastructure.Privacy;
using MediCareLocal.Infrastructure.Schedules;
using MediCareLocal.IntegrationTests.Access;
using MediCareLocal.IntegrationTests.Notifications;
using MediCareLocal.Worker;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Bookings;

/// <summary>QA-BOOK-05 and QA-BOOK-07 with the real database. The clock stands still at 3:30 pm in India until a test moves it.</summary>
public sealed class QueueTests : IAsyncLifetime
{
    private readonly MovableTime _time = new();
    private readonly ApiFactory _factory;
    private readonly WebApplicationFactory<Program> _api;
    private readonly ServiceProvider _worker;
    private readonly TenantOwner _desk = TenantOwner.New(UserRole.FrontDesk);
    private readonly string _sessionId = EntityId.New();
    private HttpClient _client = null!;
    private IMongoDatabase _database = null!;

    public QueueTests(SharedDependencies shared)
    {
        var settings = shared.Settings;
        settings["Mongo:Database"] = $"test-{Guid.NewGuid():N}";
        _factory = new ApiFactory(settings);
        _api = _factory.WithWebHostBuilder(host => host.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_time)));
        _worker = new ServiceCollection()
            .AddSingleton<TimeProvider>(_time)
            .AddLogging(logging => logging.ClearProviders())
            .AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .AddWorkerUseCases()
            .AddScoped<ICaller, TestDatabase.TestCaller>()
            .BuildServiceProvider(validateScopes: true);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    public async ValueTask InitializeAsync()
    {
        _client = _api.CreateClient();
        _database = _api.Services.GetRequiredService<IMongoDatabase>();
        await BookingData.SavePatient(_database, _desk.PatientId, phone: BookingData.PatientPhone);
        await SaveSession();
    }

    public async ValueTask DisposeAsync()
    {
        await _database.Client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName, CancellationToken.None);
        _client.Dispose();
        await _worker.DisposeAsync();
        await _api.DisposeAsync();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Queue_IsSortedByTimeAndSerialNumber_WithoutThoseWhoDoNotCome()
    {
        var late = await Save(BookingStatus.Confirmed, Now.AddMinutes(30));
        var sameTime = new[] { await Save(BookingStatus.Waiting, Now), await Save(BookingStatus.NoShow, Now) };
        var early = await Save(BookingStatus.Done, Now.AddMinutes(-30));
        var moving = await Save(BookingStatus.NeedsReschedule, Now.AddMinutes(45));
        await Save(BookingStatus.Cancelled, Now);
        await Save(BookingStatus.Rescheduled, Now);
        await BookingData.SaveBooking(_database, _desk, Now);

        using var response = await Queue();

        var items = (await Read(response)).EnumerateArray().ToList();
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal(
            [early.Id, .. sameTime.OrderBy(booking => booking.SerialNumber).Select(booking => booking.Id), late.Id, moving.Id],
            items.Select(item => ObjectId.Parse(item.GetProperty("bookingId").GetString())));
        Assert.Equal("DONE", items[0].GetProperty("status").GetString());
        Assert.Equal(early.SerialNumber, items[0].GetProperty("serialNumber").GetInt32());
        Assert.Equal(early.StartAt, items[0].GetProperty("startAt").GetDateTime());
    }

    [Fact]
    public async Task Queue_SortsBySerialNumberOnlyForTheSameTime()
    {
        // With an index MongoDB could give this order by itself.
        await _database.GetCollection<BsonDocument>("bookings").Indexes.DropAllAsync(Cancel);
        foreach (var (serialNumber, minutes) in new[] { (1, 30), (5, 0), (4, 0), (3, 0), (2, 0), (9, -30) })
        {
            await BookingData.SaveBooking(_database, _desk, Now.AddMinutes(minutes), sessionId: _sessionId, serialNumber: serialNumber);
        }

        using var response = await Queue();

        Assert.Equal([9, 2, 3, 4, 5, 1], (await Read(response)).EnumerateArray().Select(item => item.GetProperty("serialNumber").GetInt32()));
    }

    [Theory]
    [InlineData(UserRole.FrontDesk)]
    [InlineData(UserRole.ClinicAdmin)]
    [InlineData(UserRole.Doctor)]
    public async Task Queue_ShowsTheNameAndOnlyTheEndOfThePhone(UserRole role)
    {
        await Save(BookingStatus.Confirmed, Now);

        using var response = await Queue(role);

        var item = Assert.Single((await Read(response)).EnumerateArray());
        Assert.Equal(
            ["bookingId", "patientName", "phoneLast4", "serialNumber", "startAt", "status"],
            item.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        Assert.Equal(BookingData.PatientName, item.GetProperty("patientName").GetString());
        Assert.Equal(BookingData.PatientPhone[^4..], item.GetProperty("phoneLast4").GetString());
    }

    [Theory]
    [InlineData("CLOSED")]
    [InlineData("ERASED")]
    public async Task Queue_OfAPatientWhoseAccountIsClosed_HasNoPersonalData(string status)
    {
        await Save(BookingStatus.Waiting, Now);
        await Set("patients", Builders<BsonDocument>.Update.Set("status", status));

        using var response = await Queue();

        var item = Assert.Single((await Read(response)).EnumerateArray());
        Assert.Equal("", item.GetProperty("patientName").GetString());
        Assert.False(item.TryGetProperty("phoneLast4", out _));
    }

    [Fact]
    public async Task Queue_WithoutBookings_IsEmpty_AndOfAnUnknownSession_Is404()
    {
        using var empty = await Queue();
        using var unknown = await Send(HttpMethod.Get, $"sessions/{EntityId.New()}/queue");
        using var nonsense = await Send(HttpMethod.Get, "sessions/nonsense/queue");

        Assert.Empty((await Read(empty)).EnumerateArray());
        await ApiErrorTests.ReadError(unknown, HttpStatusCode.NotFound, "NOT_FOUND");
        await ApiErrorTests.ReadError(nonsense, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Change_ThroughTheDay_SavesStatusHistoryQueueVersionAndAudit()
    {
        var id = (await Save(BookingStatus.Confirmed, Now)).Id.ToString();

        foreach (var status in new[] { "WAITING", "IN_PROGRESS", "DONE" })
        {
            _time.Pass(TimeSpan.FromMinutes(5));
            using var response = await Change(id, status);
            var item = await Read(response);
            Assert.Equal(id, item.GetProperty("bookingId").GetString());
            Assert.Equal(status, item.GetProperty("status").GetString());
            Assert.Equal(BookingData.PatientName, item.GetProperty("patientName").GetString());
        }

        var stored = Assert.Single(await All("bookings"));
        Assert.Equal("DONE", stored["status"].AsString);
        Assert.True(stored["slotActive"].AsBoolean);
        Assert.Equal(["CONFIRMED", "WAITING", "IN_PROGRESS", "DONE"], HistoryOf(stored));
        Assert.Equal(Now, stored["statusHistory"][3]["at"].ToUniversalTime());
        Assert.Equal(3, await QueueVersion());
        var audits = (await All("auditLogs")).Where(entry => entry["entityId"].ToString() == id).ToList();
        Assert.Equal(["BOOKING_WAITING", "BOOKING_IN_PROGRESS", "BOOKING_DONE"], audits.Select(entry => entry["action"].AsString));
        Assert.All(audits, entry => Assert.Equal(_desk.StaffUserId, entry["actorId"].ToString()));
    }

    [Fact]
    public async Task Change_ThatIsNotAnArrow_Is409AndChangesNothing()
    {
        var id = (await Save(BookingStatus.Confirmed, Now)).Id.ToString();
        var before = await Snapshot();

        using var skipped = await Change(id, "DONE");
        using var notDone = await Change(id, "WAITING", undo: true);

        await ApiErrorTests.ReadError(skipped, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        await ApiErrorTests.ReadError(notDone, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task Change_BeforeTheDayOrTheTimeOfTheVisit_IsRefused()
    {
        var tomorrow = (await Save(BookingStatus.Confirmed, Now.AddDays(1))).Id.ToString();
        var later = (await Save(BookingStatus.Confirmed, Now.AddMinutes(1))).Id.ToString();

        using var tooEarly = await Change(tomorrow, "WAITING");
        using var notMissedYet = await Change(later, "NO_SHOW");

        await ApiErrorTests.ReadError(tooEarly, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        await ApiErrorTests.ReadError(notMissedYet, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        _time.Pass(TimeSpan.FromMinutes(1));
        using var missed = await Change(later, "NO_SHOW");
        Assert.Equal("NO_SHOW", (await Read(missed)).GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("""{ "status": "WAITING", "note": "fever" }""")]
    [InlineData("""{ "status": "CONFIRMED" }""")]
    [InlineData("""{ "status": "CANCELLED" }""")]
    [InlineData("""{ "undo": true }""")]
    public async Task Change_WithABodyThatIsNotInTheContract_IsRefused(string body)
    {
        var id = (await Save(BookingStatus.Confirmed, Now)).Id.ToString();

        using var response = await Send(
            HttpMethod.Post, $"bookings/{id}/status", content: new StringContent(body, MediaTypeHeaderValue.Parse("application/json")));

        await ApiErrorTests.ReadError(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Change_ByADoctor_IsRefused_AndSoIsTheQueueForAPatient()
    {
        var id = (await Save(BookingStatus.Confirmed, Now)).Id.ToString();

        using var doctor = await Send(HttpMethod.Post, $"bookings/{id}/status", UserRole.Doctor, JsonContent.Create(new { status = "WAITING" }));
        using var patient = await Queue(UserRole.Patient);

        await ApiErrorTests.ReadError(doctor, HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiErrorTests.ReadError(patient, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Undo_WithinTenSeconds_BringsTheBookingBack()
    {
        var id = (await Save(BookingStatus.Confirmed, Now)).Id.ToString();
        using var missed = await Change(id, "NO_SHOW");
        Assert.False(Assert.Single(await All("bookings"))["slotActive"].AsBoolean);
        _time.Pass(TimeSpan.FromSeconds(10));

        using var undone = await Change(id, "NO_SHOW", undo: true);

        Assert.Equal("CONFIRMED", (await Read(undone)).GetProperty("status").GetString());
        var stored = Assert.Single(await All("bookings"));
        Assert.Equal("CONFIRMED", stored["status"].AsString);
        Assert.True(stored["slotActive"].AsBoolean);
        Assert.Equal(["CONFIRMED"], HistoryOf(stored));
        Assert.Equal(2, await QueueVersion());
        Assert.Equal(
            ["BOOKING_NO_SHOW", "BOOKING_STATUS_UNDONE"],
            (await All("auditLogs")).Where(entry => entry["entityId"].ToString() == id).Select(entry => entry["action"].AsString));
    }

    [Fact]
    public async Task Undo_AfterTenSeconds_IsRefused()
    {
        var id = (await Save(BookingStatus.Confirmed, Now)).Id.ToString();
        using var arrived = await Change(id, "WAITING");
        _time.Pass(TimeSpan.FromSeconds(11));

        using var late = await Change(id, "WAITING", undo: true);

        await ApiErrorTests.ReadError(late, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Equal("WAITING", Assert.Single(await All("bookings"))["status"].AsString);
    }

    /// <summary>Two people at the desk tap the same button.</summary>
    [Fact]
    public async Task Change_TheSameBookingAtOnce_HappensOnce()
    {
        for (var round = 1; round <= 10; round++)
        {
            var id = (await Save(BookingStatus.Confirmed, Now)).Id.ToString();

            var answers = await AtOnce(Enumerable.Repeat(id, 5), one => Change(one, "WAITING"));

            Assert.Equal(1, answers.Count(answer => answer.StatusCode == HttpStatusCode.OK));
            Assert.Equal(4, answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict));
            var stored = (await All("bookings")).Single(booking => booking["_id"].ToString() == id);
            Assert.Equal(["CONFIRMED", "WAITING"], HistoryOf(stored));
            Assert.Equal(round, await QueueVersion());
        }
    }

    [Fact]
    public async Task Change_DifferentBookingsOfASessionAtOnce_AllWork()
    {
        var ids = new List<string>();
        for (var i = 0; i < 10; i++)
        {
            ids.Add((await Save(BookingStatus.Confirmed, Now)).Id.ToString());
        }

        var answers = await AtOnce(ids, id => Change(id, "WAITING"));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
        Assert.Equal(10, await QueueVersion());
    }

    /// <summary>
    /// A change of the session, as BOOK-06 will do it: it reads the bookings, and then writes the session. The tap comes
    /// between the two, so the change must collide and look again.
    /// </summary>
    [Fact]
    public async Task Change_WhileTheSessionChanges_MakesTheSessionChangeCollide()
    {
        var id = (await Save(BookingStatus.Confirmed, Now)).Id.ToString();
        using var other = await _database.Client.StartSessionAsync(cancellationToken: Cancel);
        other.StartTransaction(new TransactionOptions(ReadConcern.Snapshot, writeConcern: WriteConcern.WMajority));
        await _database.GetCollection<BsonDocument>("bookings").Find(other, new BsonDocument("status", "WAITING")).ToListAsync(Cancel);

        using var arrived = await Change(id, "WAITING");

        Assert.Equal(HttpStatusCode.OK, arrived.StatusCode);
        var collision = await Assert.ThrowsAnyAsync<MongoException>(() => _database.GetCollection<BsonDocument>("sessions").UpdateOneAsync(
            other, new BsonDocument("_id", ObjectId.Parse(_sessionId)), new BsonDocument("$set", new BsonDocument("status", "CANCELLED")), cancellationToken: Cancel));
        Assert.True(collision.HasErrorLabel("TransientTransactionError"));
    }

    /// <summary>The withdrawal cancels through <see cref="BookingCancellation"/>.</summary>
    [Fact]
    public async Task Cancellation_ByAWithdrawnConsent_RaisesTheQueueVersionToo()
    {
        await Save(BookingStatus.Confirmed, Now.AddMinutes(30));
        await _database.GetCollection<ConsentDocument>(ConsentDocument.Collection).InsertOneAsync(
            new ConsentDocument
            {
                Id = ObjectId.Parse(EntityId.New()),
                SubjectType = ConsentSubject.Patient,
                SubjectId = ObjectId.Parse(_desk.PatientId),
                Purpose = ConsentPurposes.AccountBooking,
                NoticeVersion = ConsentNotices.CurrentVersion,
                Locale = Locale.En,
                GrantedAt = Now,
                CreatedAt = Now,
                UpdatedAt = Now,
            },
            cancellationToken: Cancel);

        using var withdrawn = await Send(
            HttpMethod.Put,
            $"me/consents/{ConsentPurposes.AccountBooking}",
            UserRole.Patient,
            JsonContent.Create(new { granted = false, noticeVersion = ConsentNotices.CurrentVersion }));

        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        Assert.Equal("CANCELLED", Assert.Single(await All("bookings"))["status"].AsString);
        Assert.Equal(1, await QueueVersion());
    }

    [Fact]
    public async Task DayEnd_ClosesOpenBookings_AlsoWhenItRunsFourTimesAtOnceAndAgain()
    {
        var ends = new Dictionary<string, string>();
        foreach (var (status, end) in new[]
        {
            (BookingStatus.Confirmed, "NO_SHOW"),
            (BookingStatus.Waiting, "NO_SHOW"),
            (BookingStatus.InProgress, "DONE"),
            (BookingStatus.NeedsReschedule, "CANCELLED"),
            (BookingStatus.Done, "DONE"),
            (BookingStatus.NoShow, "NO_SHOW"),
            (BookingStatus.Cancelled, "CANCELLED"),
            (BookingStatus.Rescheduled, "RESCHEDULED"),
        })
        {
            ends[(await Save(status, Now)).Id.ToString()] = end;
        }

        ends[(await Save(BookingStatus.Confirmed, Now.AddDays(1))).Id.ToString()] = "CONFIRMED";
        _time.Pass(TimeSpan.FromDays(1));

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => CloseDay()));
        var after = await Snapshot();
        await CloseDay();

        Assert.Equal(after, await Snapshot());
        var stored = await All("bookings");
        Assert.All(stored, booking => Assert.Equal(ends[booking["_id"].ToString()!], booking["status"].AsString));
        Assert.All(stored, booking => Assert.Equal(booking["status"] == "DONE" || booking["status"] == "CONFIRMED", booking["slotActive"].AsBoolean));
        Assert.Equal(4, stored.Count(booking => booking["statusHistory"].AsBsonArray.Count == 2));
        Assert.Equal(4, await QueueVersion());
        Assert.Equal(
            ["BOOKING_CANCELLED", "BOOKING_DONE", "BOOKING_NO_SHOW", "BOOKING_NO_SHOW"],
            (await All("auditLogs")).Select(entry => entry["action"].AsString)
                .Where(action => action.StartsWith("BOOKING_", StringComparison.Ordinal)).Order(StringComparer.Ordinal));

        // Only the visit that is done now gets a message.
        var done = stored.Single(booking => booking["status"] == "DONE" && booking["statusHistory"].AsBsonArray.Count == 2);
        AssertRequest(Assert.Single(await All("outbox")), done["_id"].AsObjectId, Now.AddMinutes(1));
    }

    [Theory]
    [InlineData(BookingStatus.InProgress)]
    [InlineData(BookingStatus.NoShow)]
    public async Task Done_SendsTheReviewLinkAMinuteLater(BookingStatus before)
    {
        var id = (await Save(before, Now)).Id;

        using var done = await Change(id.ToString(), "DONE");

        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        AssertRequest(Assert.Single(await All("outbox")), id, Now.AddMinutes(1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task Done_TakenBackAndDoneAgain_SendsOneReviewLink(int hours)
    {
        // Also in the evening, when both links would wait for the same morning.
        _time.Pass(TimeSpan.FromHours(hours));
        var id = (await Save(BookingStatus.InProgress, Now)).Id;
        var other = (await Save(BookingStatus.InProgress, Now)).Id;
        using var otherDone = await Change(other.ToString(), "DONE");
        using var done = await Change(id.ToString(), "DONE");
        _time.Pass(TimeSpan.FromSeconds(3));
        using var undone = await Change(id.ToString(), "DONE", undo: true);

        Assert.Equal(HttpStatusCode.OK, undone.StatusCode);
        Assert.Equal(other, Assert.Single(await All("outbox"))["payload"]["bookingId"].AsObjectId);

        using var again = await Change(id.ToString(), "DONE");

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var sent = await All("outbox");
        Assert.Equal([other, id], sent.Select(request => request["payload"]["bookingId"].AsObjectId));
        AssertRequest(sent[1], id, hours == 0 ? Now.AddMinutes(1) : IndiaTime.ToUtc(IndiaTime.DateOf(Now).AddDays(1), new TimeOnly(8, 0)));
    }

    [Fact]
    public async Task DayEnd_HappensByItselfWhenTheWorkerStarts()
    {
        await Save(BookingStatus.Confirmed, Now);
        _time.Pass(TimeSpan.FromDays(1));
        using var closer = ActivatorUtilities.CreateInstance<DayCloser>(_worker);

        await closer.StartAsync(Cancel);

        await Eventually.IsTrue(async () => Assert.Single(await All("bookings"))["status"] == "NO_SHOW");
        await closer.StopAsync(Cancel);
    }

    [Fact]
    public async Task DayEnd_IsMidnightInIndia()
    {
        await Save(BookingStatus.Confirmed, Now);

        // 18:29 and 18:31 UTC are 23:59 and 00:01 in India.
        _time.Pass(Now.Date.AddHours(18).AddMinutes(29) - Now);
        await CloseDay();
        Assert.Equal("CONFIRMED", Assert.Single(await All("bookings"))["status"].AsString);

        _time.Pass(TimeSpan.FromMinutes(2));
        await CloseDay();
        Assert.Equal("NO_SHOW", Assert.Single(await All("bookings"))["status"].AsString);
    }

    [Fact]
    public async Task DayEnd_WithMoreThanOneBatch_ClosesThemAll()
    {
        for (var i = 0; i <= CloseDayHandler.MostAtOnce; i++)
        {
            await Save(BookingStatus.Waiting, Now);
        }

        _time.Pass(TimeSpan.FromDays(1));
        await CloseDay();

        Assert.All(await All("bookings"), booking => Assert.Equal("NO_SHOW", booking["status"].AsString));
    }

    [Fact]
    public async Task ANoShowOfTheDayEnd_CanBeCorrectedUntilTheEndOfTheNextDay()
    {
        var first = (await Save(BookingStatus.Waiting, Now)).Id.ToString();
        var second = (await Save(BookingStatus.Waiting, Now)).Id.ToString();
        _time.Pass(TimeSpan.FromDays(1));
        await CloseDay();

        using var reopened = await Change(first, "NO_SHOW", undo: true);
        using var corrected = await Change(first, "DONE");

        await ApiErrorTests.ReadError(reopened, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Equal("DONE", (await Read(corrected)).GetProperty("status").GetString());
        _time.Pass(TimeSpan.FromDays(1));
        using var late = await Change(second, "DONE");
        await ApiErrorTests.ReadError(late, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
    }

    private static void AssertRequest(BsonDocument sent, ObjectId bookingId, DateTime at)
    {
        Assert.Equal("REVIEW_REQUEST", sent["type"].AsString);
        Assert.Equal(new BsonDocument("bookingId", bookingId), sent["payload"].AsBsonDocument);
        Assert.Equal(at, sent["nextAttemptAt"].ToUniversalTime());
    }

    private static async Task<HttpResponseMessage[]> AtOnce<T>(IEnumerable<T> all, Func<T, Task<HttpResponseMessage>> send)
    {
        var start = new TaskCompletionSource();
        var requests = all.Select(async one =>
        {
            await start.Task;
            return await send(one);
        }).ToArray();
        start.SetResult();
        return await Task.WhenAll(requests);
    }

    private static async Task<JsonElement> Read(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private static IEnumerable<string> HistoryOf(BsonDocument booking) =>
        booking["statusHistory"].AsBsonArray.Select(change => change["status"].AsString);

    private Task<BookingDocument> Save(BookingStatus status, DateTime startAt) =>
        BookingData.SaveBooking(_database, _desk, startAt, status, _sessionId);

    private Task SaveSession() => _database.GetCollection<SessionDocument>(SessionDocument.Collection).InsertOneAsync(
        new SessionDocument
        {
            Id = ObjectId.Parse(_sessionId),
            AffiliationId = ObjectId.Parse(EntityId.New()),
            ClinicId = ObjectId.Parse(_desk.ClinicId),
            DoctorId = ObjectId.Parse(_desk.DoctorId),
            ServiceDate = ScheduleText.Of(IndiaTime.DateOf(Now)),
            StartAt = Now.AddHours(-1),
            EndAt = Now.AddHours(1),
            Mode = SessionMode.Slot,
            SlotMinutes = 15,
            FromPattern = false,
            Status = SessionStatus.Open,
            CreatedAt = Now,
            UpdatedAt = Now,
        },
        cancellationToken: Cancel);

    private async Task CloseDay()
    {
        using var closer = ActivatorUtilities.CreateInstance<DayCloser>(_worker);
        await closer.CloseAsync(Cancel);
    }

    private Task<HttpResponseMessage> Queue(UserRole role = UserRole.FrontDesk) => Send(HttpMethod.Get, $"sessions/{_sessionId}/queue", role);

    private Task<HttpResponseMessage> Change(string bookingId, string status, bool undo = false) =>
        Send(HttpMethod.Post, $"bookings/{bookingId}/status", content: JsonContent.Create(new { status, undo }));

    private async Task<HttpResponseMessage> Send(
        HttpMethod method, string path, UserRole role = UserRole.FrontDesk, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/v1/{path}") { Content = content };
        var scope = role switch
        {
            UserRole.Doctor => StaffScope.OfDoctor(_desk.DoctorId),
            UserRole.Patient => null,
            _ => StaffScope.OfClinic(_desk.ClinicId),
        };

        // The check of a token uses the real clock.
        var tokens = new AccessTokens(_api.Services.GetRequiredService<IOptions<JwtOptions>>(), TimeProvider.System);
        var token = tokens.Issue((_desk with { Role = role }).UserId, role, scope).Token;
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(request, Cancel);
    }

    private async Task<int> QueueVersion() => Assert.Single(await All("sessions")).GetValue("queueVersion", 0).AsInt32;

    private async Task<string> Snapshot()
    {
        var all = new List<string>();
        foreach (var collection in new[] { "bookings", "sessions", "auditLogs", "outbox" })
        {
            all.AddRange((await All(collection)).Select(record => $"{collection} {record.ToJson()}").Order(StringComparer.Ordinal));
        }

        return string.Join('\n', all);
    }

    private Task Set(string collection, UpdateDefinition<BsonDocument> change) =>
        _database.GetCollection<BsonDocument>(collection).UpdateManyAsync(new BsonDocument(), change, cancellationToken: Cancel);

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(new BsonDocument()).ToListAsync(Cancel);
}
