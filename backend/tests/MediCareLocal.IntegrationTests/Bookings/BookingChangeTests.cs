using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.IntegrationTests.Access;
using MediCareLocal.IntegrationTests.Notifications;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Bookings;

/// <summary>QA-BOOK-04, through HTTP and with the real database: cancel, reschedule, the link in a message, and the daily limit.</summary>
public sealed class BookingChangeTests : IAsyncLifetime
{
    private static readonly string[] Changed = ["slots", "holdOwners", "counters", "bookings", "outbox", "auditLogs", "otpSendLimits"];

    private readonly SharedDependencies _shared;
    private readonly string _name = TestWorker.NewName();
    private readonly ApiFactory _api;
    private readonly TenantOwner _patient = TenantOwner.New(UserRole.Patient);
    private HttpClient _client = null!;
    private IMongoDatabase _database = null!;

    public BookingChangeTests(SharedDependencies shared)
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

    [Theory]
    [InlineData(UserRole.Patient)]
    [InlineData(UserRole.ClinicAdmin)]
    [InlineData(UserRole.FrontDesk)]
    public async Task Cancel_FreesTheTimeAndTellsPeople(UserRole role)
    {
        var (id, slotId) = await Booked();

        using var response = await CancelBooking(id, role);

        Assert.Equal("CANCELLED", (await Read(response, HttpStatusCode.OK)).GetProperty("status").GetString());
        var booking = await One("bookings", id);
        Assert.Equal(["CONFIRMED", "CANCELLED"], booking["statusHistory"].AsBsonArray.Select(change => change["status"].AsString));
        Assert.False(booking["slotActive"].AsBoolean);
        var slot = await One("slots", slotId);
        Assert.Equal("OPEN", slot["status"].AsString);
        Assert.False(slot.Contains("bookingId"));
        var sent = Assert.Single(await All("outbox"), sent => sent["type"] == "BOOKING_CANCELLED");
        Assert.Equal(new BsonDocument("bookingId", ObjectId.Parse(id)), sent["payload"].AsBsonDocument);
        var audits = (await All("auditLogs")).Select(entry => entry["action"].AsString).ToList();
        Assert.Contains("BOOKING_CANCELLED", audits);
        Assert.Contains("SLOT_FREED", audits);
    }

    [Fact]
    public async Task Cancel_ThenBookTheSameTimeAgain_GivesANewSerialNumber()
    {
        var (id, slotId) = await Booked();
        using var cancelled = await CancelBooking(id);
        using var hold = await Hold(slotId);
        var token = (await Read(hold, HttpStatusCode.OK)).GetProperty("holdToken").GetString()!;

        using var again = await Confirm(slotId, token);

        Assert.Equal(2, (await Read(again, HttpStatusCode.Created)).GetProperty("serialNumber").GetInt32());
        Assert.Equal(1, (await One("bookings", id))["serialNumber"].AsInt32);
    }

    [Fact]
    public async Task Cancel_Twice_GivesTheSameAnswerAndTellsPeopleOnce()
    {
        var (id, _) = await Booked();
        using var first = await CancelBooking(id);
        var before = await Snapshot();

        using var second = await CancelBooking(id);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(Cancel), await second.Content.ReadAsStringAsync(Cancel));
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task Cancel_ByPatientAndClinicAtOnce_TellsPeopleOnce()
    {
        var (id, _) = await Booked();

        var answers = await AtOnce(Enumerable.Range(0, 10), i => CancelBooking(id, i % 2 == 0 ? UserRole.Patient : UserRole.FrontDesk));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
        Assert.Single(await All("outbox"), sent => sent["type"] == "BOOKING_CANCELLED");
        Assert.Equal(2, (await One("bookings", id))["statusHistory"].AsBsonArray.Count);
    }

    [Theory]
    [InlineData(BookingStatus.InProgress)]
    [InlineData(BookingStatus.Done)]
    [InlineData(BookingStatus.NoShow)]
    [InlineData(BookingStatus.Rescheduled)]
    public async Task Cancel_WhenTheStatusDoesNotAllowIt_ChangesNothing(BookingStatus status)
    {
        var booking = await BookingData.SaveBooking(_database, _patient, status: status);
        var before = await Snapshot();

        using var response = await CancelBooking(booking.Id.ToString());

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task Cancel_AfterTheVisitStarted_IsForTheClinicOnly()
    {
        var booking = await BookingData.SaveBooking(_database, _patient, DateTime.UtcNow.AddMinutes(-1), BookingStatus.Waiting);
        var id = booking.Id.ToString();

        using var patient = await CancelBooking(id);
        using var clinic = await CancelBooking(id, UserRole.FrontDesk);

        await ApiErrorTests.ReadError(patient, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Equal(HttpStatusCode.OK, clinic.StatusCode);
    }

    [Fact]
    public async Task Cancel_WhenTheSessionWasBlocked_LeavesTheSlotBlocked()
    {
        var (id, slotId) = await Booked();
        await Set("slots", slotId, Builders<BsonDocument>.Update.Set("status", "BLOCKED"));

        using var response = await CancelBooking(id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("BLOCKED", (await One("slots", slotId))["status"].AsString);
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("65f0c0ffee65f0c0ffee65f0")]
    public async Task CancelAndReschedule_WithoutSuchABooking_AreNotFound(string id)
    {
        var (slotId, token) = await Held();

        using var cancelled = await CancelBooking(id);
        using var moved = await Reschedule(id, slotId, token);

        await ApiErrorTests.ReadError(cancelled, HttpStatusCode.NotFound, "NOT_FOUND");
        await ApiErrorTests.ReadError(moved, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Theory]
    [InlineData("bookings")]
    [InlineData("slots")]
    [InlineData("auditLogs")]
    [InlineData("outbox")]
    public async Task Cancel_WhenAWriteFails_SavesNothing(string collection)
    {
        var (id, _) = await Booked();
        var before = await Snapshot();
        await Validate(collection, new BsonDocument("neverThere", new BsonDocument("$exists", true)));

        using var failed = await CancelBooking(id);

        await Validate(collection, []);
        await ApiErrorTests.ReadError(failed, HttpStatusCode.InternalServerError, "INTERNAL_ERROR");
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task Reschedule_ClosesTheOldBookingAndCreatesANewOne()
    {
        var (id, oldSlot) = await Booked(bookingFor: "FAMILY");
        var (newSlot, token) = await Held();

        using var response = await Reschedule(id, newSlot, token);

        var answer = await Read(response, HttpStatusCode.Created);
        var newId = answer.GetProperty("id").GetString()!;
        Assert.NotEqual(id, newId);
        Assert.Equal("CONFIRMED", answer.GetProperty("status").GetString());
        Assert.Equal("FAMILY", answer.GetProperty("bookingFor").GetString());
        var (before, after) = (await One("bookings", id), await One("bookings", newId));
        Assert.Equal(["CONFIRMED", "RESCHEDULED"], before["statusHistory"].AsBsonArray.Select(change => change["status"].AsString));
        Assert.False(before["slotActive"].AsBoolean);
        Assert.Equal(id, after["rescheduledFrom"].ToString());
        Assert.Equal("OPEN", (await One("slots", oldSlot))["status"].AsString);
        Assert.Equal(newId, (await One("slots", newSlot))["bookingId"].ToString());
        Assert.Empty(await All("holdOwners"));
        Assert.DoesNotContain(await All("outbox"), sent => sent["type"] == "BOOKING_CANCELLED");
        Assert.Single(await All("outbox"), sent => sent["payload"]["bookingId"].ToString() == newId);
        Assert.Contains(await All("auditLogs"), entry => entry["action"] == "BOOKING_RESCHEDULED" && entry["entityId"].ToString() == id);
    }

    [Fact]
    public async Task Reschedule_OnTheSameDate_NeverReusesTheSerialNumber()
    {
        var evening = IndiaTime.ToUtc(IndiaTime.DateOf(DateTime.UtcNow).AddDays(2), new TimeOnly(18, 0));
        var (id, _) = await Booked(evening);
        var (slotId, token) = await Held(evening.AddMinutes(15));

        using var response = await Reschedule(id, slotId, token);

        Assert.Equal(2, (await Read(response, HttpStatusCode.Created)).GetProperty("serialNumber").GetInt32());
        Assert.Equal(1, (await One("bookings", id))["serialNumber"].AsInt32);
    }

    [Fact]
    public async Task Reschedule_ABookingThatTheDoctorChanged_Works()
    {
        var booking = await BookingData.SaveBooking(_database, _patient, status: BookingStatus.NeedsReschedule);
        var (slotId, token) = await Held();

        using var response = await Reschedule(booking.Id.ToString(), slotId, token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("RESCHEDULED", (await One("bookings", booking.Id.ToString()))["status"].AsString);
    }

    [Theory]
    [InlineData(BookingStatus.Waiting, 60)]
    [InlineData(BookingStatus.InProgress, 60)]
    [InlineData(BookingStatus.Done, 60)]
    [InlineData(BookingStatus.NoShow, 60)]
    [InlineData(BookingStatus.Cancelled, 60)]
    [InlineData(BookingStatus.Rescheduled, 60)]
    [InlineData(BookingStatus.Confirmed, -1)]
    [InlineData(BookingStatus.NeedsReschedule, -1)]
    public async Task Reschedule_WhenTheOldVisitDoesNotAllowIt_ChangesNothing(BookingStatus status, int minutes)
    {
        var booking = await BookingData.SaveBooking(_database, _patient, DateTime.UtcNow.AddMinutes(minutes), status);
        var (slotId, token) = await Held();
        var before = await Snapshot();

        using var response = await Reschedule(booking.Id.ToString(), slotId, token);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task Reschedule_WithoutAGoodHold_KeepsTheOldBooking()
    {
        var (id, _) = await Booked();
        var (slotId, token) = await Held();
        var before = await Snapshot();

        using var wrong = await Reschedule(id, slotId, "wrong");
        await ApiErrorTests.ReadError(wrong, HttpStatusCode.Conflict, "HOLD_INVALID");
        Assert.Equal(before, await Snapshot());

        await Set("slots", slotId, Builders<BsonDocument>.Update.Set("holdExpiresAt", DateTime.UtcNow.AddSeconds(-1)));
        before = await Snapshot();
        using var expired = await Reschedule(id, slotId, token);
        await ApiErrorTests.ReadError(expired, HttpStatusCode.Gone, "HOLD_EXPIRED");
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task Reschedule_WhenTheDoctorIsNoLongerVisible_KeepsTheOldBooking()
    {
        var (id, _) = await Booked();
        var (slotId, token) = await Held();
        await Set("doctors", _patient.DoctorId, Builders<BsonDocument>.Update.Set("verificationStatus", "SUSPENDED"));
        var before = await Snapshot();

        using var response = await Reschedule(id, slotId, token);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "SLOT_UNAVAILABLE");
        Assert.Equal(before, await Snapshot());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reschedule_ToAnotherDoctorOrClinic_IsRefused(bool otherDoctor)
    {
        var (id, _) = await Booked();
        var other = otherDoctor ? _patient with { DoctorId = EntityId.New() } : _patient with { ClinicId = EntityId.New() };
        await TenantCases.SaveActiveLink(_database, other);
        var (slotId, token) = await BookingData.SaveHeldSlot(_database, other);
        var before = await Snapshot();

        using var response = await Reschedule(id, slotId, token);

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task Reschedule_ByAPatientWhoIsNotActive_IsRefused()
    {
        var (id, _) = await Booked();
        var (slotId, token) = await Held();
        await Set("patients", _patient.PatientId, Builders<BsonDocument>.Update.Set("status", "CLOSED"));

        using var response = await Reschedule(id, slotId, token);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Reschedule_WithAnUnknownField_IsRefused()
    {
        var (id, _) = await Booked();
        var (slotId, token) = await Held();

        using var response = await Post(
            $"/api/v1/bookings/{id}/reschedule", new { slotId, holdToken = token, note = "fever" }, Guid.NewGuid().ToString());

        await ApiErrorTests.ReadError(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Reschedule_WithTheSameKeyAgain_GivesTheSameBooking_AlsoAtOnce()
    {
        var (id, _) = await Booked();
        var (slotId, token) = await Held();
        var key = Guid.NewGuid().ToString();

        var answers = await AtOnce(Enumerable.Range(0, 10), _ => Reschedule(id, slotId, token, key));

        var texts = await Task.WhenAll(answers.Select(answer => answer.Content.ReadAsStringAsync(Cancel)));
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Created, answer.StatusCode));
        Assert.Single(texts.Distinct());
        Assert.Equal(2, (await All("bookings")).Count);
    }

    [Fact]
    public async Task Reschedule_WithAKeyOfAnotherBooking_IsRefused()
    {
        var (first, firstToken) = await Held();
        var key = Guid.NewGuid().ToString();
        using var confirmed = await Confirm(first, firstToken, key: key);
        var id = (await Read(confirmed, HttpStatusCode.Created)).GetProperty("id").GetString()!;
        var (slotId, token) = await Held();

        using var response = await Reschedule(id, slotId, token, key);
        using var sameSlot = await Reschedule(id, first, firstToken, key);

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        await ApiErrorTests.ReadError(sameSlot, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Equal("CONFIRMED", (await One("bookings", id))["status"].AsString);
    }

    [Fact]
    public async Task Confirm_WithTheKeyOfAMove_IsRefused()
    {
        var (id, _) = await Booked();
        var (slotId, token) = await Held();
        var key = Guid.NewGuid().ToString();
        using var moved = await Reschedule(id, slotId, token, key);
        Assert.Equal(HttpStatusCode.Created, moved.StatusCode);
        var before = await Snapshot();

        using var response = await Confirm(slotId, token, key: key);

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Equal(before, await Snapshot());
    }

    [Fact]
    public async Task Reschedule_ToTwoTimesAtOnce_MovesOnce()
    {
        var (id, _) = await Booked();
        var slots = new[] { await Held(), await Held() };

        var answers = await AtOnce(slots, slot => Reschedule(id, slot.SlotId, slot.Token));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], answers.Select(answer => answer.StatusCode).Order());
        Assert.Single(await All("bookings"), booking => booking["status"] == "CONFIRMED");
        Assert.Single(await All("slots"), slot => slot["status"] == "BOOKED");
    }

    [Fact]
    public async Task RescheduleWhileTheClinicCancels_NeverKeepsTwoTimes()
    {
        for (var round = 0; round < 8; round++)
        {
            await _database.GetCollection<BsonDocument>("bookings").DeleteManyAsync(new BsonDocument(), Cancel);
            await _database.GetCollection<BsonDocument>("slots").DeleteManyAsync(new BsonDocument(), Cancel);
            await _database.GetCollection<BsonDocument>("otpSendLimits").DeleteManyAsync(new BsonDocument(), Cancel);
            var (id, _) = await Booked();
            var (slotId, token) = await Held();

            var answers = await AtOnce(
                Enumerable.Range(0, 2), i => i == 0 ? Reschedule(id, slotId, token) : CancelBooking(id, UserRole.FrontDesk));

            Assert.Single(answers, answer => answer.IsSuccessStatusCode);
            Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.Conflict);
            var moved = answers[0].IsSuccessStatusCode;
            Assert.Equal(moved ? 1 : 0, (await All("bookings")).Count(booking => booking["slotActive"].AsBoolean));
            Assert.Equal(moved ? 1 : 0, (await All("slots")).Count(slot => slot["status"] == "BOOKED"));
        }
    }

    [Fact]
    public async Task Reschedule_WithTheMostUpcomingBookings_IsStillPossible()
    {
        var (id, _) = await Booked();
        for (var i = 0; i < 4; i++)
        {
            await BookingData.SaveBooking(_database, _patient);
        }

        var (slotId, token) = await Held();

        using var response = await Reschedule(id, slotId, token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("patients")]
    [InlineData("otpSendLimits")]
    [InlineData("slots")]
    [InlineData("counters")]
    [InlineData("bookings")]
    [InlineData("auditLogs")]
    [InlineData("outbox")]
    public async Task Reschedule_WhenAWriteFails_KeepsTheOldBooking(string collection)
    {
        var (id, _) = await Booked();
        var (slotId, token) = await Held();
        var before = await Snapshot();
        await Validate(collection, new BsonDocument("neverThere", new BsonDocument("$exists", true)));

        using var failed = await Reschedule(id, slotId, token);

        await Validate(collection, []);
        await ApiErrorTests.ReadError(failed, HttpStatusCode.InternalServerError, "INTERNAL_ERROR");
        Assert.Equal(before, await Snapshot());
        using var again = await Reschedule(id, slotId, token);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task BookingAndCancelling_MoreThanTenTimesInADay_IsRefused_AlsoWithANewAccount()
    {
        for (var i = 0; i < 9; i++)
        {
            var (id, _) = await Booked();
            using var cancelled = await CancelBooking(id);
            Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        }

        // Moving a booking sends messages too, so it counts.
        var (last, _) = await Booked();
        var (slotId, token) = await Held();
        var before = await Snapshot();
        using var moved = await Reschedule(last, slotId, token);
        await ApiErrorTests.ReadError(moved, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
        Assert.InRange(moved.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromHours(23), TimeSpan.FromHours(24));
        Assert.Equal(before, await Snapshot());

        await Set("patients", _patient.PatientId, Builders<BsonDocument>.Update.Set("status", "CLOSED"));
        var again = EntityId.New();
        await BookingData.SavePatient(_database, again, phone: BookingData.PatientPhone);
        using var newAccount = await Confirm(slotId, token, patient: again);
        await ApiErrorTests.ReadError(newAccount, HttpStatusCode.TooManyRequests, "RATE_LIMITED");

        var other = EntityId.New();
        await BookingData.SavePatient(_database, other);
        using var otherPhone = await Confirm(slotId, token, patient: other);
        Assert.Equal(HttpStatusCode.Created, otherPhone.StatusCode);
    }

    [Fact]
    public async Task TheDailyLimit_WithOneBookingLeft_LetsOneOfManyThrough_WhenTheyArriveAtOnce()
    {
        var (id, _) = await Booked();
        var nine = new BsonArray(Enumerable.Repeat((BsonValue)DateTime.UtcNow.AddHours(-1), 9));
        await _database.GetCollection<BsonDocument>("otpSendLimits").UpdateManyAsync(
            new BsonDocument(), Builders<BsonDocument>.Update.Set("sentAt", nine), cancellationToken: Cancel);
        var slots = new[] { await Held(), await Held(), await Held(), await Held() };

        // One of them moves the first booking, because a move uses the same limit.
        var answers = await AtOnce(
            Enumerable.Range(0, slots.Length),
            i => i == 0 ? Reschedule(id, slots[i].SlotId, slots[i].Token) : Confirm(slots[i].SlotId, slots[i].Token));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.Created);
        Assert.Equal(3, answers.Count(answer => answer.StatusCode == HttpStatusCode.TooManyRequests));
        Assert.Equal(2, (await All("bookings")).Count);
        Assert.Equal(10, Assert.Single(await All("otpSendLimits"))["sentAt"].AsBsonArray.Count);
    }

    [Fact]
    public async Task TheDailyLimit_LetsPeopleCancel_AndMoveWhatTheDoctorChanged_AndEndsAfterADay()
    {
        var limits = _database.GetCollection<BsonDocument>("otpSendLimits");
        var (id, _) = await Booked();
        var full = new BsonArray(Enumerable.Repeat((BsonValue)DateTime.UtcNow.AddHours(-1), 10));
        await limits.UpdateManyAsync(new BsonDocument(), Builders<BsonDocument>.Update.Set("sentAt", full), cancellationToken: Cancel);
        var changed = await BookingData.SaveBooking(_database, _patient, status: BookingStatus.NeedsReschedule);
        var (slotId, token) = await Held();

        using var cancelled = await CancelBooking(id);
        using var moved = await Reschedule(changed.Id.ToString(), slotId, token);

        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal(HttpStatusCode.Created, moved.StatusCode);

        var old = new BsonArray(Enumerable.Repeat((BsonValue)DateTime.UtcNow.AddHours(-25), 10));
        await limits.UpdateManyAsync(new BsonDocument(), Builders<BsonDocument>.Update.Set("sentAt", old), cancellationToken: Cancel);
        await Booked();
        var expiry = Assert.Single(await All("otpSendLimits"))["expiresAt"].ToUniversalTime() - DateTime.UtcNow;
        Assert.InRange(expiry, TimeSpan.FromHours(23), TimeSpan.FromHours(24));
    }

    [Fact]
    public async Task Link_FromAMessage_OpensTheBookingAfterTheLogin()
    {
        var (id, _) = await Booked();
        await using var worker = new TestWorker(_shared, _name, planner: typeof(BookingConfirmedPlanner));
        await worker.StartAsync();
        await Eventually.IsTrue(async () => (await worker.All("fakeMessages")).Count == 4);
        var texts = (await worker.All("fakeMessages"))
            .Where(message => message["template"] == "booking_confirmed").Select(message => message["text"].AsString).ToList();
        Assert.Equal(2, texts.Count);

        foreach (var text in texts)
        {
            var token = text.Split("/bookings#token=")[1].Split('\n')[0].Trim();
            using var opened = await Open(token, Token(UserRole.Patient));
            Assert.Equal(id, (await Read(opened, HttpStatusCode.OK)).GetProperty("id").GetString());
            using var nobody = await Open(token, authorization: null);
            await ApiErrorTests.ReadError(nobody, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        }

        Assert.All(
            (await worker.All("fakeMessages")).Where(message => message["template"] == "booking_confirmed_clinic"),
            message => Assert.DoesNotContain("token", message["text"].AsString, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Link_ThatWasNotMadeHere_IsRefused()
    {
        var (id, _) = await Booked();
        var good = BookingData.LinkTokenOf(id);
        var other = BookingData.LinkTokenOf(EntityId.New());

        foreach (var bad in new[] { id, $"{id}.", "nonsense", good[..^1], $"{id}.{other.Split('.')[1]}", $"{good}.more" })
        {
            using var refused = await Open(bad, Token(UserRole.Patient));
            await ApiErrorTests.ReadError(refused, HttpStatusCode.BadRequest, "LINK_INVALID");
        }

        using var missing = await Open(token: null, Token(UserRole.Patient));
        await ApiErrorTests.ReadError(missing, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Messages_AboutAMovedBooking_NameTheOldAndTheNewTime()
    {
        var day = IndiaTime.DateOf(DateTime.UtcNow).AddDays(2);
        var (id, _) = await Booked(IndiaTime.ToUtc(day, new TimeOnly(18, 0)));
        var (slotId, token) = await Held(IndiaTime.ToUtc(day, new TimeOnly(19, 30)));
        using var moved = await Reschedule(id, slotId, token);
        await using var worker = new TestWorker(_shared, _name, planner: typeof(BookingConfirmedPlanner));
        await worker.StartAsync();
        await Eventually.IsTrue(async () => (await worker.All("fakeMessages")).Count == 4 && await worker.OutboxIsAll("SENT"));

        var messages = await worker.All("fakeMessages");

        // The message about the first time is out of date, so nobody gets it.
        Assert.Equal(
            ["booking_rescheduled", "booking_rescheduled", "booking_rescheduled_clinic", "booking_rescheduled_clinic"],
            messages.Select(message => message["template"].AsString).Order(StringComparer.Ordinal));
        Assert.All(messages, message =>
        {
            Assert.Contains("6:00 PM", message["text"].AsString, StringComparison.Ordinal);
            Assert.Contains("7:30 PM", message["text"].AsString, StringComparison.Ordinal);
        });
        Assert.All(
            messages.Where(message => message["template"] == "booking_rescheduled_clinic"),
            message => Assert.DoesNotContain(BookingData.PatientName, message.ToJson(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task EveryChange_NeedsTheRightLogin()
    {
        var (id, _) = await Booked();
        var (slotId, holdToken) = await Held();
        var body = new { slotId, holdToken };
        var key = Guid.NewGuid().ToString();

        using var nobody = await Post($"/api/v1/bookings/{id}/cancel", body: null, key: null, authorization: null);
        using var doctor = await Post($"/api/v1/bookings/{id}/cancel", body: null, key: null, Token(UserRole.Doctor));
        using var clinic = await Post($"/api/v1/bookings/{id}/reschedule", body, key, Token(UserRole.FrontDesk));
        using var noLogin = await Post($"/api/v1/bookings/{id}/reschedule", body, key, authorization: null);

        await ApiErrorTests.ReadError(nobody, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        await ApiErrorTests.ReadError(doctor, HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiErrorTests.ReadError(clinic, HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiErrorTests.ReadError(noLogin, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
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

    private string Token(UserRole role, string? patient = null) => _api.Services.GetRequiredService<IAccessTokens>().Issue(
        role == UserRole.Patient ? patient ?? _patient.PatientId : _patient.StaffUserId,
        role,
        role switch
        {
            UserRole.Doctor => StaffScope.OfDoctor(_patient.DoctorId),
            UserRole.ClinicAdmin or UserRole.FrontDesk => StaffScope.OfClinic(_patient.ClinicId),
            _ => null,
        }).Token;

    private Task<(string SlotId, string Token)> Held(DateTime? startAt = null) =>
        BookingData.SaveHeldSlot(_database, _patient, startAt);

    private async Task<(string Id, string SlotId)> Booked(DateTime? startAt = null, string bookingFor = "SELF")
    {
        var (slotId, token) = await Held(startAt);
        using var response = await Confirm(slotId, token, bookingFor: bookingFor);
        return ((await Read(response, HttpStatusCode.Created)).GetProperty("id").GetString()!, slotId);
    }

    private Task<HttpResponseMessage> Confirm(
        string slotId, string holdToken, string? patient = null, string bookingFor = "SELF", string? key = null) =>
        Post("/api/v1/bookings", new { slotId, holdToken, bookingFor }, key ?? Guid.NewGuid().ToString(), Token(UserRole.Patient, patient));

    private Task<HttpResponseMessage> CancelBooking(string id, UserRole role = UserRole.Patient) =>
        Post($"/api/v1/bookings/{id}/cancel", body: null, key: null, Token(role));

    private Task<HttpResponseMessage> Reschedule(string id, string slotId, string holdToken, string? key = null) =>
        Post($"/api/v1/bookings/{id}/reschedule", new { slotId, holdToken }, key ?? Guid.NewGuid().ToString());

    private Task<HttpResponseMessage> Hold(string slotId) => Post($"/api/v1/slots/{slotId}/hold", body: null, key: null);

    private Task<HttpResponseMessage> Post(string address, object? body, string? key) => Post(address, body, key, Token(UserRole.Patient));

    private async Task<HttpResponseMessage> Post(string address, object? body, string? key, string? authorization)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = authorization is null ? null : new AuthenticationHeaderValue("Bearer", authorization);
        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        return await _client.SendAsync(request, Cancel);
    }

    private async Task<HttpResponseMessage> Open(string? token, string? authorization)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/bookings/by-link");
        request.Headers.Authorization = authorization is null ? null : new AuthenticationHeaderValue("Bearer", authorization);
        if (token is not null)
        {
            request.Headers.Add("X-Booking-Link", token);
        }

        return await _client.SendAsync(request, Cancel);
    }

    /// <summary>With a rule that no document passes, every write to the collection fails.</summary>
    private Task Validate(string collection, BsonDocument validator) => _database.RunCommandAsync<BsonDocument>(
        new BsonDocument { ["collMod"] = collection, ["validator"] = validator }, cancellationToken: Cancel);

    private async Task<string> Snapshot()
    {
        var all = new List<string>();
        foreach (var collection in Changed)
        {
            all.AddRange((await All(collection)).Select(record => $"{collection} {record.ToJson()}").Order(StringComparer.Ordinal));
        }

        return string.Join('\n', all);
    }

    private Task Set(string collection, string id, UpdateDefinition<BsonDocument> change) =>
        _database.GetCollection<BsonDocument>(collection).UpdateOneAsync(
            new BsonDocument("_id", ObjectId.Parse(id)), change, cancellationToken: Cancel);

    private async Task<BsonDocument> One(string collection, string id) =>
        Assert.Single(await All(collection), record => record["_id"].ToString() == id);

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(new BsonDocument()).ToListAsync(Cancel);
}
