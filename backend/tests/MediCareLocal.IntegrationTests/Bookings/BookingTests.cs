using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Infrastructure.Privacy;
using MediCareLocal.IntegrationTests.Access;
using MediCareLocal.IntegrationTests.Notifications;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Bookings;

/// <summary>QA-BOOK-03, through HTTP and with the real database.</summary>
public sealed class BookingTests : IAsyncLifetime
{
    private static readonly string[] Changed = ["slots", "holdOwners", "counters", "bookings", "outbox", "auditLogs"];

    private readonly SharedDependencies _shared;
    private readonly string _name = TestWorker.NewName();
    private readonly ApiFactory _api;
    private readonly TenantOwner _patient = TenantOwner.New(UserRole.Patient);
    private HttpClient _client = null!;
    private IMongoDatabase _database = null!;

    public BookingTests(SharedDependencies shared)
    {
        _shared = shared;
        var settings = shared.Settings;
        settings["Mongo:Database"] = _name;
        settings["RateLimits:hold:Requests"] = "10000";
        settings["RateLimits:booking:Requests"] = "10000";
        _api = new ApiFactory(settings);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _client = _api.CreateClient(new() { HandleCookies = false });
        _database = _api.Services.GetRequiredService<IMongoDatabase>();
        await TenantCases.SaveActiveLink(_database, _patient);
        await BookingData.SavePatient(_database, _patient.PatientId, phone: BookingData.PatientPhone);
    }

    public async ValueTask DisposeAsync()
    {
        await _database.Client.DropDatabaseAsync(_name, CancellationToken.None);
        _client.Dispose();
        await _api.DisposeAsync();
    }

    [Fact]
    public async Task Confirm_AHold_SavesSlotBookingSerialEventAndAuditTogether()
    {
        var (slotId, token) = await Held();

        using var response = await Confirm(slotId, token, bookingFor: "FAMILY");

        var answer = await Read(response, HttpStatusCode.Created);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var booking = Assert.Single(await All("bookings"));
        var slot = Assert.Single(await All("slots"));
        var id = booking["_id"].AsObjectId;
        Assert.Equal(id.ToString(), answer.GetProperty("id").GetString());
        Assert.Equal(1, answer.GetProperty("serialNumber").GetInt32());
        Assert.Equal("CONFIRMED", answer.GetProperty("status").GetString());
        Assert.Equal("FAMILY", answer.GetProperty("bookingFor").GetString());
        Assert.Equal(slot["serviceDate"].AsString, answer.GetProperty("serviceDate").GetString());
        Assert.StartsWith("Doctor ", answer.GetProperty("doctorName").GetString(), StringComparison.Ordinal);
        Assert.StartsWith("Clinic ", answer.GetProperty("clinicName").GetString(), StringComparison.Ordinal);
        Assert.Equal("Kolkata", answer.GetProperty("clinicAddress").GetProperty("city").GetString());

        Assert.Equal("BOOKED", slot["status"].AsString);
        Assert.Equal(id, slot["bookingId"].AsObjectId);
        Assert.False(slot.Contains("holdTokenHash"));
        Assert.False(slot.Contains("holdExpiresAt"));
        Assert.Equal(_patient.PatientId, booking["patientId"].ToString());
        Assert.Equal(slotId, booking["slotId"].ToString());
        Assert.True(booking["slotActive"].AsBoolean);
        Assert.Equal("CONFIRMED", Assert.Single(booking["statusHistory"].AsBsonArray)["status"].AsString);
        Assert.Empty(await All("holdOwners"));
        var counter = Assert.Single(await All("counters"));
        Assert.Equal($"serial:{_patient.DoctorId}:{_patient.ClinicId}:{slot["serviceDate"].AsString}", counter["_id"].AsString);
        var sent = Assert.Single(await All("outbox"));
        Assert.Equal("BOOKING_CONFIRMED", sent["type"].AsString);
        Assert.Equal(new BsonDocument("bookingId", id), sent["payload"].AsBsonDocument);
        var audit = Assert.Single(await All("auditLogs"), entry => entry["action"] == "BOOKING_CONFIRMED");
        Assert.Equal(_patient.PatientId, audit["actorId"].ToString());
        Assert.Equal(id, audit["entityId"].AsObjectId);
    }

    /// <summary>The names of the fields are the rule of D-15: there is no place for anything medical.</summary>
    [Fact]
    public async Task Confirm_StoresOnlyTheFieldsOfTheDataModel()
    {
        await Booked();

        string[] allowed =
        [
            "_id", "bookingFor", "clinicId", "createdAt", "doctorId", "idempotencyKey", "patientId", "schemaVersion", "serialNumber",
            "serviceDate", "sessionId", "slotActive", "slotId", "startAt", "status", "statusHistory", "updatedAt",
        ];
        Assert.Equal(allowed, Assert.Single(await All("bookings")).Names.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Confirm_WithAFieldThatIsNotInTheContract_IsRefused()
    {
        var (slotId, token) = await Held();

        using var response = await Send(new { slotId, holdToken = token, bookingFor = "SELF", note = "fever" }, Guid.NewGuid().ToString());

        await ApiErrorTests.ReadError(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        Assert.Empty(await All("bookings"));
    }

    [Fact]
    public async Task Confirm_AfterARealHold_FreesTheDeviceAndThePatientForTheNextHold()
    {
        var (first, _) = await Held();
        var (second, _) = await Held();
        await Set("slots", [], Builders<BsonDocument>.Update.Set("status", "OPEN"));
        await _database.GetCollection<BsonDocument>("holdOwners").DeleteManyAsync(new BsonDocument(), Cancel);
        using var hold = await Hold(first);
        var token = (await Read(hold, HttpStatusCode.OK)).GetProperty("holdToken").GetString()!;
        using var tooEarly = await Hold(second);
        await ApiErrorTests.ReadError(tooEarly, HttpStatusCode.Conflict, "HOLD_LIMIT_REACHED");

        using var confirmed = await Confirm(first, token);

        Assert.Equal(HttpStatusCode.Created, confirmed.StatusCode);
        using var next = await Hold(second);
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        using var taken = await Hold(first, "another-device", patient: null);
        await ApiErrorTests.ReadError(taken, HttpStatusCode.Conflict, "SLOT_UNAVAILABLE");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-uuid")]
    public async Task Confirm_WithoutAGoodIdempotencyKey_IsRefused(string? key)
    {
        var (slotId, token) = await Held();

        using var response = await Send(new { slotId, holdToken = token, bookingFor = "SELF" }, key);

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Empty(await All("bookings"));
    }

    [Fact]
    public async Task Confirm_WithTheSameKeyAgain_GivesTheSameAnswerAndOneBooking()
    {
        var (slotId, token) = await Held();
        var key = Guid.NewGuid().ToString();

        using var first = await Confirm(slotId, token, key);
        var before = await Snapshot();
        using var second = await Confirm(slotId.ToUpperInvariant(), token, key);

        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(Cancel), await second.Content.ReadAsStringAsync(Cancel));
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task Confirm_WithTheSameKeyAtOnce_GivesTheSameAnswerAndOneBooking()
    {
        for (var round = 1; round <= 5; round++)
        {
            await Set("bookings", [], Builders<BsonDocument>.Update.Set("startAt", DateTime.UtcNow.AddDays(-1)));
            var (slotId, token) = await Held();
            var key = Guid.NewGuid().ToString();

            var answers = await AtOnce(Enumerable.Range(0, 10), _ => Confirm(slotId, token, key));

            var texts = await Task.WhenAll(answers.Select(answer => answer.Content.ReadAsStringAsync(Cancel)));
            Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Created, answer.StatusCode));
            Assert.Single(texts.Distinct());
            Assert.Equal(round, (await All("bookings")).Count);
            Assert.Equal(round, (await All("outbox")).Count);
        }
    }

    [Fact]
    public async Task Confirm_AnotherSlotWithAUsedKey_IsRefusedAndKeepsTheHold()
    {
        var key = Guid.NewGuid().ToString();
        var (first, firstToken) = await Held();
        var (second, secondToken) = await Held();
        using var booked = await Confirm(first, firstToken, key);

        using var other = await Confirm(second, secondToken, key);

        Assert.Equal(HttpStatusCode.Created, booked.StatusCode);
        await ApiErrorTests.ReadError(other, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Equal("HELD", (await Slot(second))["status"].AsString);
    }

    [Fact]
    public async Task Confirm_TwoSlotsWithOneKeyAtOnce_BooksOne()
    {
        var slots = new[] { await Held(), await Held() };
        var key = Guid.NewGuid().ToString();

        var answers = await AtOnce(slots, slot => Confirm(slot.SlotId, slot.Token, key));

        Assert.Equal(
            [HttpStatusCode.Created, HttpStatusCode.UnprocessableEntity], answers.Select(answer => answer.StatusCode).Order());
        Assert.Single(await All("bookings"));
    }

    [Fact]
    public async Task Confirm_WithTheKeyOfAnotherPatient_IsABookingOfItsOwn()
    {
        var key = Guid.NewGuid().ToString();
        var (first, firstToken) = await Held();
        var (second, secondToken) = await Held();
        var other = await NewPatient();
        using var mine = await Confirm(first, firstToken, key);

        using var theirs = await Confirm(second, secondToken, key, other);

        Assert.NotEqual(
            (await Read(mine, HttpStatusCode.Created)).GetProperty("id").GetString(),
            (await Read(theirs, HttpStatusCode.Created)).GetProperty("id").GetString());
    }

    [Fact]
    public async Task Confirm_WithAWrongTokenOrSlot_IsRefusedAndChangesNothing()
    {
        var (slotId, token) = await Held();
        var (other, _) = await Held();
        var before = await Snapshot();

        foreach (var (slot, proof) in new[] { (slotId, "wrong"), (other, token), (EntityId.New(), token), ("nonsense", token) })
        {
            using var refused = await Confirm(slot, proof);
            await ApiErrorTests.ReadError(refused, HttpStatusCode.Conflict, "HOLD_INVALID");
        }

        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task Confirm_WithAnExpiredHold_Is410_AndHoldInvalidOnceSomebodyElseHasIt()
    {
        var (slotId, token) = await Held();
        await Set("slots", [], Builders<BsonDocument>.Update.Set("holdExpiresAt", DateTime.UtcNow.AddSeconds(-1)));
        var before = await Snapshot();

        using var expired = await Confirm(slotId, token);

        await ApiErrorTests.ReadError(expired, HttpStatusCode.Gone, "HOLD_EXPIRED");
        Assert.Equal(before, await Snapshot());
        using var next = await Hold(slotId, "another-device", patient: null);
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        using var late = await Confirm(slotId, token);
        await ApiErrorTests.ReadError(late, HttpStatusCode.Conflict, "HOLD_INVALID");
        Assert.Equal("HELD", (await Slot(slotId))["status"].AsString);
    }

    [Fact]
    public async Task Confirm_AVisitThatHasStartedSinceTheHold_IsRefused()
    {
        var (slotId, token) = await Held(DateTime.UtcNow.AddSeconds(-1));

        using var response = await Confirm(slotId, token);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "SLOT_UNAVAILABLE");
        Assert.Empty(await All("bookings"));
    }

    [Theory]
    [InlineData("doctors", "verificationStatus", "SUSPENDED")]
    [InlineData("doctors", "verificationStatus", "PENDING")]
    [InlineData("clinics", "status", "SUSPENDED")]
    [InlineData("clinics", "status", "CLOSED")]
    [InlineData("affiliations", "status", "ENDED")]
    public async Task Confirm_WhenTheDoctorOrClinicIsNoLongerVisible_IsRefused(string collection, string field, string value)
    {
        var (slotId, token) = await Held();
        await Set(collection, [], Builders<BsonDocument>.Update.Set(field, value));
        var before = await Snapshot();

        using var response = await Confirm(slotId, token);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "SLOT_UNAVAILABLE");
        Assert.Equal(before, await Snapshot());
    }

    [Theory]
    [InlineData(PatientStatus.Closed)]
    [InlineData(PatientStatus.Erased)]
    public async Task Confirm_ByAPatientWhoIsNotActive_IsRefused(PatientStatus status)
    {
        var (slotId, token) = await Held();
        var before = await Snapshot();

        using var response = await Confirm(slotId, token, patient: await NewPatient(status));

        await ApiErrorTests.ReadError(response, HttpStatusCode.Forbidden, "FORBIDDEN");
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task Confirm_WithoutALoginOrAsStaff_IsRefused()
    {
        var (slotId, token) = await Held();
        var body = new { slotId, holdToken = token, bookingFor = "SELF" };

        using var nobody = await Send(body, Guid.NewGuid().ToString(), authorization: null);
        using var doctor = await Send(body, Guid.NewGuid().ToString(), Token(UserRole.Doctor, EntityId.New()));

        await ApiErrorTests.ReadError(nobody, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        await ApiErrorTests.ReadError(doctor, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    /// <summary>The counter does not exist before the first of them, so its creation is part of the race.</summary>
    [Fact]
    public async Task Confirm_TwentyAtOnceInOneSession_GivesTheNumbersOneToTwenty()
    {
        for (var round = 0; round < 3; round++)
        {
            // Without dropping it, so that its indexes stay.
            await _database.GetCollection<BsonDocument>("bookings").DeleteManyAsync(new BsonDocument(), Cancel);
            await _database.DropCollectionAsync("counters", Cancel);
            var start = IndiaTime.ToUtc(IndiaTime.DateOf(DateTime.UtcNow).AddDays(2 + round), new TimeOnly(18, 0));
            var session = EntityId.New();
            List<(string Patient, string SlotId, string Token)> people = [];
            for (var i = 0; i < 20; i++)
            {
                var (slotId, token) = await Held(start.AddMinutes(5 * i), session);
                people.Add((await NewPatient(), slotId, token));
            }

            var answers = await AtOnce(people, person => Confirm(person.SlotId, person.Token, patient: person.Patient));

            var numbers = new List<int>();
            foreach (var answer in answers)
            {
                numbers.Add((await Read(answer, HttpStatusCode.Created)).GetProperty("serialNumber").GetInt32());
            }

            Assert.Equal(Enumerable.Range(1, 20), numbers.Order());
            Assert.Equal(20, Assert.Single(await All("counters"))["value"].AsInt32);
        }
    }

    [Fact]
    public async Task SerialNumbers_StartAgainOnAnotherDateInIndia()
    {
        // 18:29 and 18:31 UTC are 23:59 and 00:01 in India.
        var evening = DateTime.UtcNow.Date.AddDays(3).AddHours(18);

        var numbers = new List<(int Number, string Date)>();
        foreach (var minute in new[] { 27, 29, 31 })
        {
            var booking = await Booked(startAt: evening.AddMinutes(minute));
            numbers.Add((booking.GetProperty("serialNumber").GetInt32(), booking.GetProperty("serviceDate").GetString()!));
        }

        Assert.Equal([1, 2, 1], numbers.Select(number => number.Number));
        Assert.Equal(numbers[0].Date, numbers[1].Date);
        Assert.NotEqual(numbers[1].Date, numbers[2].Date);
    }

    /// <summary>A real failure of the database at each write, one after the other. Only the deletion of the hold owner cannot be made to fail.</summary>
    [Theory]
    [InlineData("patients")]
    [InlineData("slots")]
    [InlineData("counters")]
    [InlineData("bookings")]
    [InlineData("auditLogs")]
    [InlineData("outbox")]
    public async Task Confirm_WhenAWriteFails_SavesNothing(string collection)
    {
        var (slotId, token) = await Held();
        var before = await Snapshot();
        await Validate(collection, new BsonDocument("neverThere", new BsonDocument("$exists", true)));

        using var failed = await Confirm(slotId, token);

        await Validate(collection, []);
        await ApiErrorTests.ReadError(failed, HttpStatusCode.InternalServerError, "INTERNAL_ERROR");
        Assert.Equal(before, await Snapshot());
        using var again = await Confirm(slotId, token);
        Assert.Equal(1, (await Read(again, HttpStatusCode.Created)).GetProperty("serialNumber").GetInt32());
    }

    [Fact]
    public async Task Confirm_MoreThanFiveUpcoming_IsRefused_AlsoAtOnce()
    {
        await BookingData.SaveBooking(_database, _patient, DateTime.UtcNow.AddDays(-1), BookingStatus.Done);
        await BookingData.SaveBooking(_database, _patient, status: BookingStatus.Cancelled);
        var held = new List<(string SlotId, string Token)>();
        for (var i = 0; i < 8; i++)
        {
            held.Add(await Held());
        }

        var answers = await AtOnce(held, slot => Confirm(slot.SlotId, slot.Token));

        Assert.Equal(5, answers.Count(answer => answer.StatusCode == HttpStatusCode.Created));
        foreach (var refused in answers.Where(answer => answer.StatusCode != HttpStatusCode.Created))
        {
            await ApiErrorTests.ReadError(refused, HttpStatusCode.Conflict, "BOOKING_LIMIT_REACHED");
        }

        Assert.Equal(3, (await All("slots")).Count(slot => slot["status"] == "HELD"));
    }

    [Fact]
    public async Task Confirm_AfterAnAdminChangedTheLimit_UsesIt()
    {
        await _database.GetCollection<BsonDocument>("settings").InsertOneAsync(
            new BsonDocument { { "_id", "booking.maxUpcoming" }, { "value", 1 } }, cancellationToken: Cancel);
        var (firstSlot, firstToken) = await Held();
        var (secondSlot, secondToken) = await Held();

        using var first = await Confirm(firstSlot, firstToken);
        using var second = await Confirm(secondSlot, secondToken);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        await ApiErrorTests.ReadError(second, HttpStatusCode.Conflict, "BOOKING_LIMIT_REACHED");
    }

    [Fact]
    public async Task List_ShowsOnlyOwnBookings_LatestFirst_PageByPage()
    {
        var sameTime = DateTime.UtcNow.AddDays(3);
        var saved = new List<string>();
        foreach (var start in new[] { DateTime.UtcNow.AddDays(-9), sameTime, sameTime, DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(5) })
        {
            saved.Add((await BookingData.SaveBooking(_database, _patient, start)).Id.ToString());
        }

        await BookingData.SaveBooking(_database, _patient with { PatientId = EntityId.New() });

        var (seen, cursor, pages) = (new List<JsonElement>(), (string?)null, 0);
        do
        {
            using var response = await Get($"/api/v1/bookings?limit=2{(cursor is null ? "" : $"&cursor={cursor}")}");
            var page = await Read(response, HttpStatusCode.OK);
            seen.AddRange(page.GetProperty("items").EnumerateArray());
            cursor = page.GetProperty("nextCursor").GetString();
            pages++;
        }
        while (cursor is not null);

        Assert.Equal(3, pages);
        Assert.Equal(saved.Order(StringComparer.Ordinal), seen.Select(item => item.GetProperty("id").GetString()!).Order(StringComparer.Ordinal));
        var times = seen.Select(item => item.GetProperty("startAt").GetDateTime()).ToList();
        Assert.Equal(times.OrderDescending(), times);
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=51")]
    [InlineData("cursor=nonsense")]
    [InlineData("cursor=!!")]
    [InlineData("cursor=65f0c0ffee65f0c0ffee65f0")]
    public async Task List_WithABadPage_IsRefused(string query)
    {
        using var response = await Get($"/api/v1/bookings?{query}");

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task List_WithTheCursorOfAnotherPatient_IsRefused()
    {
        var theirs = await BookingData.SaveBooking(_database, _patient with { PatientId = EntityId.New() });

        using var response = await Get($"/api/v1/bookings?cursor={theirs.Id}");

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task WithdrawAccount_CancelsWhatHasNotStarted_AndFreesTheTimes()
    {
        await SaveConsent();
        var booked = (await Booked()).GetProperty("id").GetString();
        var moved = await BookingData.SaveBooking(_database, _patient, DateTime.UtcNow.AddDays(2), BookingStatus.NeedsReschedule);
        var past = await BookingData.SaveBooking(_database, _patient, DateTime.UtcNow.AddDays(-2), BookingStatus.Done);
        var running = await BookingData.SaveBooking(_database, _patient, DateTime.UtcNow.AddMinutes(5), BookingStatus.InProgress);
        var stranger = await BookingData.SaveBooking(_database, _patient with { PatientId = EntityId.New() });

        using var response = await Withdraw();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var statuses = (await All("bookings")).ToDictionary(booking => booking["_id"].ToString()!, booking => booking);
        Assert.Equal("CANCELLED", statuses[booked!]["status"].AsString);
        Assert.Equal(["CONFIRMED", "CANCELLED"], statuses[booked!]["statusHistory"].AsBsonArray.Select(change => change["status"].AsString));
        Assert.False(statuses[booked!]["slotActive"].AsBoolean);
        Assert.Equal("CANCELLED", statuses[moved.Id.ToString()]["status"].AsString);
        Assert.Equal("DONE", statuses[past.Id.ToString()]["status"].AsString);
        Assert.Equal("IN_PROGRESS", statuses[running.Id.ToString()]["status"].AsString);
        Assert.Equal("CONFIRMED", statuses[stranger.Id.ToString()]["status"].AsString);
        var slot = Assert.Single(await All("slots"));
        Assert.Equal("OPEN", slot["status"].AsString);
        Assert.False(slot.Contains("bookingId"));
        Assert.Equal(2, (await All("outbox")).Count(sent => sent["type"] == "BOOKING_CANCELLED"));
        Assert.Equal(2, (await All("auditLogs")).Count(entry => entry["action"] == "BOOKING_CANCELLED"));
    }

    [Fact]
    public async Task Confirm_OfATimeThatWasCancelled_GivesANewNumber()
    {
        await SaveConsent();
        var first = await Booked();
        using var withdrawn = await Withdraw();
        var slotId = (await All("slots")).Single()["_id"].ToString()!;
        using var hold = await Hold(slotId, "another-device", patient: null);
        var token = (await Read(hold, HttpStatusCode.OK)).GetProperty("holdToken").GetString()!;

        using var second = await Confirm(slotId, token, patient: await NewPatient());

        Assert.Equal(1, first.GetProperty("serialNumber").GetInt32());
        Assert.Equal(2, (await Read(second, HttpStatusCode.Created)).GetProperty("serialNumber").GetInt32());
    }

    [Fact]
    public async Task ConfirmWhileTheAccountCloses_NeverLeavesAnOpenBooking()
    {
        for (var round = 0; round < 10; round++)
        {
            await _database.DropCollectionAsync("consents", Cancel);
            await Set("patients", [], Builders<BsonDocument>.Update.Set("status", "ACTIVE"));
            await SaveConsent();
            var (slotId, token) = await Held();

            var answers = await AtOnce(Enumerable.Range(0, 2), i => i == 0 ? Confirm(slotId, token) : Withdraw());
            using var confirmed = answers[0];
            using var withdrawn = answers[1];

            Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
            Assert.Contains(confirmed.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Forbidden });
            Assert.DoesNotContain(await All("bookings"), booking => booking["status"] == "CONFIRMED");
            Assert.DoesNotContain(await All("slots"), slot => slot["status"] == "BOOKED");
        }
    }

    [Fact]
    public async Task Messages_ReachThePatientAndTheClinic_WithoutNamingThePatientToTheClinic()
    {
        var start = IndiaTime.ToUtc(IndiaTime.DateOf(DateTime.UtcNow).AddDays(2), new TimeOnly(19, 30));
        await Booked(startAt: start);
        await using var worker = new TestWorker(_shared, _name, planner: typeof(BookingConfirmedPlanner));
        await worker.StartAsync();
        await Eventually.IsTrue(async () => (await worker.All("fakeMessages")).Count == 4);

        var messages = await worker.All("fakeMessages");
        var toPatient = messages.Where(message => message["template"] == "booking_confirmed").ToList();
        Assert.Equal(
            [("EMAIL", BookingData.PatientEmail), ("SMS", BookingData.PatientPhone)],
            toPatient.Select(message => (message["channel"].AsString, message["to"].AsString)).Order());
        var toClinic = messages.Where(message => message["template"] == "booking_confirmed_clinic").ToList();
        Assert.Equal(["EMAIL", "SMS"], toClinic.Select(message => message["channel"].AsString).Order(StringComparer.Ordinal));
        var date = IndiaTime.DateOf(start).ToString("d MMM yyyy", CultureInfo.InvariantCulture);
        Assert.All(messages, message =>
        {
            Assert.Contains(date, message["text"].AsString, StringComparison.Ordinal);
            Assert.Contains("7:30 PM", message["text"].AsString, StringComparison.Ordinal);
            Assert.Contains("erial number 1", message["text"].AsString.Replace(":", "", StringComparison.Ordinal), StringComparison.Ordinal);
        });
        Assert.All(toClinic, message =>
        {
            foreach (var personal in new[] { BookingData.PatientName, BookingData.PatientEmail, BookingData.PatientPhone })
            {
                Assert.DoesNotContain(personal, message.ToJson(), StringComparison.Ordinal);
            }
        });
    }

    [Fact]
    public async Task Messages_AfterTheAccountClosed_ReachTheClinicOnly()
    {
        await SaveConsent();
        await Booked();
        using var withdrawn = await Withdraw();
        await using var worker = new TestWorker(_shared, _name, planner: typeof(BookingConfirmedPlanner));
        await worker.StartAsync();
        await Eventually.IsTrue(async () => (await worker.All("notifications")).Count == 8 && await worker.OutboxIsAll("SENT"));
        await Eventually.IsTrue(async () => (await worker.All("fakeMessages")).Count == 2);

        Assert.All(await worker.All("fakeMessages"), message => Assert.Equal("booking_cancelled_clinic", message["template"].AsString));
        var skipped = (await worker.All("notifications")).Where(record => record["status"] == "SKIPPED").ToList();
        Assert.Equal(4, skipped.Count(record => record["skipReason"] == "PERSON_ERASED"));
        Assert.Equal(2, skipped.Count(record => record["skipReason"] == "BOOKING_CHANGED"));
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

    private static async Task<JsonElement> Read(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private string Token(UserRole role, string id) => _api.Services.GetRequiredService<IAccessTokens>().Issue(id, role).Token;

    private Task<(string SlotId, string Token)> Held(DateTime? startAt = null, string? sessionId = null) =>
        BookingData.SaveHeldSlot(_database, _patient, startAt, sessionId);

    private async Task<JsonElement> Booked(DateTime? startAt = null)
    {
        var (slotId, token) = await Held(startAt);
        using var response = await Confirm(slotId, token);
        return await Read(response, HttpStatusCode.Created);
    }

    private Task<HttpResponseMessage> Confirm(
        string slotId, string token, string? key = null, string? patient = null, string bookingFor = "SELF") =>
        Send(
            new { slotId, holdToken = token, bookingFor },
            key ?? Guid.NewGuid().ToString(),
            Token(UserRole.Patient, patient ?? _patient.PatientId));

    private Task<HttpResponseMessage> Send(object body, string? key) => Send(body, key, Token(UserRole.Patient, _patient.PatientId));

    private async Task<HttpResponseMessage> Send(object body, string? key, string? authorization)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/bookings") { Content = JsonContent.Create(body) };
        request.Headers.Authorization = authorization is null ? null : new AuthenticationHeaderValue("Bearer", authorization);
        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        return await _client.SendAsync(request, Cancel);
    }

    private async Task<HttpResponseMessage> Get(string address)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(UserRole.Patient, _patient.PatientId));
        return await _client.SendAsync(request, Cancel);
    }

    private Task<HttpResponseMessage> Hold(string slotId) => Hold(slotId, "device", _patient.PatientId);

    private async Task<HttpResponseMessage> Hold(string slotId, string device, string? patient)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/slots/{slotId}/hold");
        request.Headers.Add("Cookie", $"cm_device={device}");
        request.Headers.Authorization =
            patient is null ? null : new AuthenticationHeaderValue("Bearer", Token(UserRole.Patient, patient));
        return await _client.SendAsync(request, Cancel);
    }

    private async Task<HttpResponseMessage> Withdraw()
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/me/consents/account_booking")
        {
            Content = JsonContent.Create(new { granted = false, noticeVersion = ConsentNotices.CurrentVersion }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(UserRole.Patient, _patient.PatientId));
        return await _client.SendAsync(request, Cancel);
    }

    private Task SaveConsent() => _database.GetCollection<ConsentDocument>(ConsentDocument.Collection).InsertOneAsync(
        new ConsentDocument
        {
            Id = ObjectId.Parse(EntityId.New()),
            SubjectType = ConsentSubject.Patient,
            SubjectId = ObjectId.Parse(_patient.PatientId),
            Purpose = ConsentPurposes.AccountBooking,
            NoticeVersion = ConsentNotices.CurrentVersion,
            Locale = Locale.En,
            GrantedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        },
        cancellationToken: Cancel);

    private async Task<string> NewPatient(PatientStatus status = PatientStatus.Active)
    {
        var id = EntityId.New();
        await BookingData.SavePatient(_database, id, status);
        return id;
    }

    /// <summary>With a rule that no document passes, every write to the collection fails.</summary>
    private async Task Validate(string collection, BsonDocument validator)
    {
        if (!(await (await _database.ListCollectionNamesAsync(cancellationToken: Cancel)).ToListAsync(Cancel)).Contains(collection))
        {
            await _database.CreateCollectionAsync(collection, cancellationToken: Cancel);
        }

        await _database.RunCommandAsync<BsonDocument>(
            new BsonDocument { ["collMod"] = collection, ["validator"] = validator }, cancellationToken: Cancel);
    }

    private async Task<string> Snapshot()
    {
        var all = new List<string>();
        foreach (var collection in Changed)
        {
            all.AddRange((await All(collection)).Select(record => $"{collection} {record.ToJson()}").Order(StringComparer.Ordinal));
        }

        return string.Join('\n', all);
    }

    private Task Set(string collection, BsonDocument filter, UpdateDefinition<BsonDocument> change) =>
        _database.GetCollection<BsonDocument>(collection).UpdateManyAsync(filter, change, cancellationToken: Cancel);

    private async Task<BsonDocument> Slot(string slotId) => (await All("slots")).Single(slot => slot["_id"].ToString() == slotId);

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(new BsonDocument()).ToListAsync(Cancel);
}
