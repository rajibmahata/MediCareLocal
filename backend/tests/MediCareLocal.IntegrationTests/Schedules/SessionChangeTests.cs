using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Privacy;
using MediCareLocal.IntegrationTests.Access;
using MediCareLocal.IntegrationTests.Bookings;
using MediCareLocal.IntegrationTests.Notifications;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Schedules;

/// <summary>
/// QA-BOOK-06, through HTTP and with the real database: a doctor cancels sessions that have bookings. The clock stands
/// still at 3:30 pm in India until a test moves it.
/// </summary>
public sealed class SessionChangeTests : IAsyncLifetime
{
    private static readonly string[] Changed =
        ["sessions", "sessionTemplates", "daysOff", "slots", "bookings", "outbox", "auditLogs", "doctors"];

    private readonly SharedDependencies _shared;
    private readonly string _name = TestWorker.NewName();
    private readonly MovableTime _time = new();
    private readonly ApiFactory _factory;
    private readonly WebApplicationFactory<Program> _api;
    private readonly TenantOwner _doctor = TenantOwner.New(UserRole.Doctor);
    private HttpClient _client = null!;
    private IMongoDatabase _database = null!;
    private string _linkId = null!;

    public SessionChangeTests(SharedDependencies shared)
    {
        _shared = shared;
        var settings = shared.Settings;
        settings["Mongo:Database"] = _name;
        foreach (var policy in new[] { "schedule", "hold", "booking" })
        {
            settings[$"RateLimits:{policy}:Requests"] = "10000";
        }

        _factory = new ApiFactory(settings);
        _api = _factory.WithWebHostBuilder(host => host.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_time)));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private DateOnly Today => IndiaTime.DateOf(_time.GetUtcNow().UtcDateTime);

    public async ValueTask InitializeAsync()
    {
        _client = _api.CreateClient(new() { HandleCookies = false });
        _database = _api.Services.GetRequiredService<IMongoDatabase>();
        _linkId = await TenantCases.SaveActiveLink(_database, _doctor);
    }

    public async ValueTask DisposeAsync()
    {
        await _database.Client.DropDatabaseAsync(_name, CancellationToken.None);
        _client.Dispose();
        await _api.DisposeAsync();
        await _factory.DisposeAsync();
    }

    [Theory]
    [InlineData(UserRole.Doctor)]
    [InlineData(UserRole.ClinicAdmin)]
    public async Task Cancel_ASessionWithThreeBookings_AsksAllThreeForANewTime(UserRole role)
    {
        var sessionId = await CreateSession(Today.AddDays(1));
        Booked[] booked = [await Book(sessionId, 0), await Book(sessionId, 1), await Book(sessionId, 5)];
        using var held = await Hold(await SlotOf(sessionId, 7));

        var preview = await Read(await Send(HttpMethod.Get, $"sessions/{sessionId}/change-preview", role));
        using var response = await CancelSession(sessionId, role);

        Assert.Equal(3, preview.GetProperty("affectedBookings").GetInt32());
        Assert.True(preview.GetProperty("canChange").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var session = Assert.Single(await All("sessions"));
        Assert.Equal("CANCELLED", session["status"].AsString);
        Assert.Equal("BY_HAND", session["cancelReason"].AsString);
        Assert.All(await All("slots"), slot => Assert.True(slot["status"] == "BLOCKED" && !slot.Contains("holdTokenHash")));
        Assert.All(await All("bookings"), booking =>
        {
            Assert.Equal(["CONFIRMED", "NEEDS_RESCHEDULE"], HistoryOf(booking));
            Assert.Equal("NEEDS_RESCHEDULE", booking["status"].AsString);
            Assert.False(booking["slotActive"].AsBoolean);
        });
        var events = await Changes();
        Assert.Equal(
            booked.Select(one => one.Id).Order(StringComparer.Ordinal),
            events.Where(payload => payload.Contains("bookingId")).Select(payload => payload["bookingId"].ToString()!).Order(StringComparer.Ordinal));
        Assert.Equal(session["changeId"], Assert.Single(events, payload => payload.Contains("changeId"))["changeId"]);
        var audits = (await All("auditLogs")).Select(entry => entry["action"].AsString).ToList();
        Assert.Equal(3, audits.Count(action => action == "BOOKING_NEEDS_RESCHEDULE"));
        Assert.Single(audits, action => action == "SESSION_CANCELLED");
    }

    [Fact]
    public async Task Cancel_Twice_GivesTheSameAnswerAndTellsPeopleOnce()
    {
        var sessionId = await CreateSession(Today.AddDays(1));
        await Book(sessionId, 0);
        using var first = await CancelSession(sessionId);
        var before = await Snapshot();

        using var second = await CancelSession(sessionId);
        var preview = await Preview(sessionId);

        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Equal(before, await Snapshot());
        Assert.Equal((0, false), preview);
    }

    [Fact]
    public async Task Cancel_WithoutBookings_TellsNobody()
    {
        var sessionId = await CreateSession(Today.AddDays(1));

        using var response = await CancelSession(sessionId);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await Changes());
    }

    [Theory]
    [InlineData("WAITING")]
    [InlineData("IN_PROGRESS")]
    public async Task EveryChange_WhileAPatientIsThere_IsRefusedAndChangesNothing(string status)
    {
        using var pattern = await SetPattern("18:00", "19:00");
        var sessionId = await SessionOn(Today);
        await Book(sessionId, 0);
        var there = await Book(sessionId, 1);
        using var arrived = await Move(there.Id, "WAITING");
        if (status == "IN_PROGRESS")
        {
            using var called = await Move(there.Id, "IN_PROGRESS");
            Assert.Equal(HttpStatusCode.OK, called.StatusCode);
        }

        var before = await Snapshot();

        var preview = await Preview(sessionId);
        using var cancelled = await CancelSession(sessionId);
        using var dayOff = await DayOff(HttpMethod.Put, Today);
        using var noPattern = await Send(HttpMethod.Put, $"affiliations/{_linkId}/templates", body: Array.Empty<object>());

        Assert.Equal((2, false), preview);
        await ApiErrorTests.ReadError(cancelled, HttpStatusCode.Conflict, "SESSION_IN_USE");
        await ApiErrorTests.ReadError(dayOff, HttpStatusCode.Conflict, "SESSION_IN_USE");
        await ApiErrorTests.ReadError(noPattern, HttpStatusCode.Conflict, "SESSION_IN_USE");
        Assert.Equal(before, await Snapshot());
    }

    /// <summary>The doctor falls ill at 6:20 pm. One patient was seen early, one did not come, and two are still to come.</summary>
    [Fact]
    public async Task Cancel_DuringTheSession_LeavesClosedVisitsAndLetsTheOthersMoveAfterTheirTime()
    {
        var sessionId = await CreateSession(Today);
        var other = await CreateSession(Today.AddDays(2));
        var (seen, missed) = (await Book(sessionId, 3), await Book(sessionId, 0));
        var (late, next) = (await Book(sessionId, 1), await Book(sessionId, 2));
        PassUntil(Today, "18:20");
        foreach (var status in new[] { "WAITING", "IN_PROGRESS", "DONE" })
        {
            using var moved = await Move(seen.Id, status);
            Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        }

        using var noShow = await Move(missed.Id, "NO_SHOW");
        Assert.Equal(HttpStatusCode.OK, noShow.StatusCode);

        using var response = await CancelSession(sessionId);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["DONE", "NO_SHOW", "NEEDS_RESCHEDULE", "NEEDS_RESCHEDULE"], await StatusOf(seen, missed, late, next));

        // The time of a visit that was seen early is free again for another session.
        using var again = await PostSession(Today, "18:45", "19:00");
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);

        PassUntil(Today, "19:30");
        var (slotId, token) = await Held(await SlotOf(other, 0));
        using var reschedule = await Send(
            HttpMethod.Post, $"bookings/{late.Id}/reschedule", UserRole.Patient, new { slotId, holdToken = token }, late.PatientId, Guid.NewGuid().ToString());
        using var cancel = await Send(HttpMethod.Post, $"bookings/{next.Id}/cancel", UserRole.Patient, patient: next.PatientId);
        Assert.Equal(HttpStatusCode.Created, reschedule.StatusCode);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal(["RESCHEDULED", "CANCELLED"], await StatusOf(late, next));
        Assert.Equal("BLOCKED", (await One("slots", next.SlotId))["status"].AsString);
    }

    [Fact]
    public async Task Cancel_WhenTheSessionIsOver_IsRefused()
    {
        var sessionId = await CreateSession(Today);
        PassUntil(Today, "20:00");
        var before = await Snapshot();

        using var response = await CancelSession(sessionId);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Equal((0, false), await Preview(sessionId));
        Assert.Equal(before, await Snapshot());
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("65f0c0ffee65f0c0ffee65f0")]
    public async Task Cancel_AnUnknownSession_Is404(string id)
    {
        using var cancel = await CancelSession(id);
        using var preview = await Send(HttpMethod.Get, $"sessions/{id}/change-preview");

        await ApiErrorTests.ReadError(cancel, HttpStatusCode.NotFound, "NOT_FOUND");
        await ApiErrorTests.ReadError(preview, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Theory]
    [InlineData(UserRole.FrontDesk)]
    [InlineData(UserRole.Patient)]
    public async Task Cancel_ByTheFrontDeskOrAPatient_IsRefused(UserRole role)
    {
        var sessionId = await CreateSession(Today.AddDays(1));

        using var cancel = await CancelSession(sessionId, role);
        using var preview = await Send(HttpMethod.Get, $"sessions/{sessionId}/change-preview", role);

        await ApiErrorTests.ReadError(cancel, HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiErrorTests.ReadError(preview, HttpStatusCode.Forbidden, "FORBIDDEN");
        Assert.Equal("OPEN", Assert.Single(await All("sessions"))["status"].AsString);
    }

    /// <summary>No new session can be planned then, but the patients must know that nobody is there.</summary>
    [Theory]
    [InlineData("clinics", "status")]
    [InlineData("doctors", "verificationStatus")]
    public async Task Cancel_WhenTheClinicOrTheDoctorIsSuspended_Works(string collection, string field)
    {
        var sessionId = await CreateSession(Today.AddDays(1));
        var booked = await Book(sessionId, 0);
        await _database.GetCollection<BsonDocument>(collection).UpdateManyAsync(
            new BsonDocument(), Builders<BsonDocument>.Update.Set(field, "SUSPENDED"), cancellationToken: Cancel);

        using var response = await CancelSession(sessionId);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["NEEDS_RESCHEDULE"], await StatusOf(booked));
    }

    [Fact]
    public async Task Cancel_ASessionOfThePattern_StaysCancelledWhenThePatternIsSavedAgain()
    {
        using var pattern = await SetPattern("18:00", "19:00");
        var sessionId = await SessionOn(Today.AddDays(3));

        using var response = await CancelSession(sessionId);
        using var again = await SetPattern("18:00", "19:00");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal("CANCELLED", Assert.Single(await SessionsOn(Today.AddDays(3)))["status"].AsString);
    }

    [Fact]
    public async Task DayOff_WithABooking_AsksForANewTime_AndTheBookingCanMoveBackWhenItIsRemoved()
    {
        var date = Today.AddDays(3);
        using var pattern = await SetPattern("18:00", "19:00");
        var booked = await Book(await SessionOn(date), 0);
        var elsewhere = await Book(await SessionOn(date.AddDays(1)), 0);

        using var dayOff = await DayOff(HttpMethod.Put, date);

        Assert.Equal(HttpStatusCode.NoContent, dayOff.StatusCode);
        Assert.Equal(["NEEDS_RESCHEDULE", "CONFIRMED"], await StatusOf(booked, elsewhere));
        Assert.Equal("DAY_OFF", Assert.Single(await SessionsOn(date))["cancelReason"].AsString);
        Assert.Equal(2, (await Changes()).Count);

        using var removed = await DayOff(HttpMethod.Delete, date);
        Assert.Equal(["NEEDS_RESCHEDULE"], await StatusOf(booked));
        var back = Assert.Single(await SessionsOn(date), session => session["status"] == "OPEN")["_id"].ToString()!;
        var (slotId, token) = await Held(await SlotOf(back, 0));
        using var moved = await Send(
            HttpMethod.Post, $"bookings/{booked.Id}/reschedule", UserRole.Patient, new { slotId, holdToken = token }, booked.PatientId, Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Created, moved.StatusCode);
    }

    [Fact]
    public async Task Pattern_ThatEndsSessionsWithBookings_AsksForNewTimesWithOneSummary()
    {
        using var pattern = await SetPattern("18:00", "19:00");
        var first = await Book(await SessionOn(Today.AddDays(3)), 0);
        var second = await Book(await SessionOn(Today.AddDays(5)), 1);

        using var changed = await SetPattern("17:00", "18:30");

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(["NEEDS_RESCHEDULE", "NEEDS_RESCHEDULE"], await StatusOf(first, second));
        var ended = (await All("sessions")).Where(session => session["status"] == "CANCELLED").ToList();
        Assert.All(ended, session => Assert.Equal("PATTERN_CHANGED", session["cancelReason"].AsString));
        var events = await Changes();
        Assert.Equal(2, events.Count(payload => payload.Contains("bookingId")));
        var changeId = Assert.Single(events, payload => payload.Contains("changeId"))["changeId"];
        Assert.All(ended, session => Assert.Equal(changeId, session["changeId"]));
    }

    [Fact]
    public async Task Cancel_WhenAnyPartCannotBeSaved_ChangesNothing()
    {
        foreach (var collection in new[] { "slots", "bookings", "outbox", "auditLogs" })
        {
            var sessionId = await CreateSession(Today.AddDays(1), collection.Length % 24);
            await Book(sessionId, 0);
            var before = await Snapshot();
            await Validate(collection, new BsonDocument("never", true));

            using var failed = await CancelSession(sessionId);

            Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
            Assert.Equal(before, await Snapshot());
            await Validate(collection, []);
            using var done = await CancelSession(sessionId);
            Assert.Equal(HttpStatusCode.NoContent, done.StatusCode);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancelling_WhilePatientsBook_LeavesNoConfirmedBooking(bool byDayOff)
    {
        for (var round = 0; round < 10; round++)
        {
            var date = Today.AddDays(1 + round);
            var sessionId = await CreateSession(date);
            var holds = new List<(string SlotId, string Token, string PatientId)>();
            for (var i = 0; i < 4; i++)
            {
                var (slotId, token) = await Held(await SlotOf(sessionId, i));
                holds.Add((slotId, token, await NewPatient()));
            }

            var start = new TaskCompletionSource();
            var confirms = holds.Select(async hold =>
            {
                await start.Task;
                return await Confirm(hold.SlotId, hold.Token, hold.PatientId);
            }).ToArray();
            var cancel = Task.Run(
                async () =>
                {
                    await start.Task;
                    return byDayOff ? await DayOff(HttpMethod.Put, date) : await CancelSession(sessionId);
                },
                Cancel);
            start.SetResult();

            var confirmed = (await Task.WhenAll(confirms)).Count(answer => answer.StatusCode == HttpStatusCode.Created);
            Assert.Equal(HttpStatusCode.NoContent, (await cancel).StatusCode);
            var bookings = (await All("bookings")).Where(booking => booking["sessionId"].ToString() == sessionId).ToList();
            Assert.Equal(confirmed, bookings.Count);
            Assert.All(bookings, booking => Assert.Equal("NEEDS_RESCHEDULE", booking["status"].AsString));
            Assert.All(
                (await All("slots")).Where(slot => slot["sessionId"].ToString() == sessionId),
                slot => Assert.Equal("BLOCKED", slot["status"].AsString));
        }
    }

    [Fact]
    public async Task Cancel_WhileAPatientArrives_EitherRefusesOrAsksForANewTime()
    {
        for (var round = 0; round < 10; round++)
        {
            var sessionId = await CreateSession(Today, startHour: 17 + (round / 2), startMinute: round % 2 * 30, minutes: 30);
            var booked = await Book(sessionId, 0);
            var start = new TaskCompletionSource();
            var arrival = Task.Run(
                async () =>
                {
                    await start.Task;
                    return await Move(booked.Id, "WAITING");
                },
                Cancel);
            var cancel = Task.Run(
                async () =>
                {
                    await start.Task;
                    return await CancelSession(sessionId);
                },
                Cancel);
            start.SetResult();

            var hasArrived = (await arrival).StatusCode == HttpStatusCode.OK;

            Assert.Equal(hasArrived ? HttpStatusCode.Conflict : HttpStatusCode.NoContent, (await cancel).StatusCode);
            Assert.Equal([hasArrived ? "WAITING" : "NEEDS_RESCHEDULE"], await StatusOf(booked));
            Assert.Equal(hasArrived ? "OPEN" : "CANCELLED", (await One("sessions", sessionId))["status"].AsString);
        }
    }

    [Fact]
    public async Task Cancel_ByDoctorAndClinicAtOnce_TellsPeopleOnce()
    {
        var sessionId = await CreateSession(Today.AddDays(1));
        await Book(sessionId, 0);

        var answers = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(i => CancelSession(sessionId, i % 2 == 0 ? UserRole.Doctor : UserRole.ClinicAdmin)));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode));
        Assert.Equal(2, (await Changes()).Count);
    }

    /// <summary>A patient of a cancelled session who is CONFIRMED again would never hear that there is no visit.</summary>
    [Fact]
    public async Task Undo_ANoShowAfterTheSessionWasCancelled_IsRefused()
    {
        var sessionId = await CreateSession(Today);
        var booked = await Book(sessionId, 0);
        PassUntil(Today, "18:01");
        using var missed = await Move(booked.Id, "NO_SHOW");
        using var cancelled = await CancelSession(sessionId);

        using var undone = await Move(booked.Id, "NO_SHOW", undo: true);

        await ApiErrorTests.ReadError(undone, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Equal(["NO_SHOW"], await StatusOf(booked));
    }

    [Fact]
    public async Task Undo_WhileTheSessionIsCancelled_LeavesNoConfirmedBooking()
    {
        for (var round = 0; round < 10; round++)
        {
            // One after the other from 6 pm, and the clock moves with them.
            var start = new TimeOnly(18, 0).AddMinutes(round * 15);
            var sessionId = await CreateSession(Today, start.Hour, start.Minute, minutes: 15);
            var booked = await Book(sessionId, 0);
            PassUntil(Today, start.ToString("HH:mm", null));
            using var missed = await Move(booked.Id, "NO_SHOW");
            Assert.Equal(HttpStatusCode.OK, missed.StatusCode);

            var undo = Move(booked.Id, "NO_SHOW", undo: true);
            var cancel = CancelSession(sessionId);

            Assert.Equal(HttpStatusCode.NoContent, (await cancel).StatusCode);
            var isUndone = (await undo).StatusCode == HttpStatusCode.OK;
            Assert.Equal([isUndone ? "NEEDS_RESCHEDULE" : "NO_SHOW"], await StatusOf(booked));
        }
    }

    /// <summary>The time of the booking has passed, but its visit never started.</summary>
    [Fact]
    public async Task ClosingTheAccount_CancelsABookingThatNeedsANewTime_AlsoAfterItsTime()
    {
        var sessionId = await CreateSession(Today);
        var booked = await Book(sessionId, 0);
        PassUntil(Today, "18:30");
        using var cancelled = await CancelSession(sessionId);
        await _database.GetCollection<ConsentDocument>(ConsentDocument.Collection).InsertOneAsync(
            new ConsentDocument
            {
                Id = ObjectId.Parse(EntityId.New()),
                SubjectType = ConsentSubject.Patient,
                SubjectId = ObjectId.Parse(booked.PatientId),
                Purpose = ConsentPurposes.AccountBooking,
                NoticeVersion = ConsentNotices.CurrentVersion,
                Locale = Locale.En,
                GrantedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            },
            cancellationToken: Cancel);

        using var withdrawn = await Send(
            HttpMethod.Put,
            $"me/consents/{ConsentPurposes.AccountBooking}",
            UserRole.Patient,
            new { granted = false, noticeVersion = ConsentNotices.CurrentVersion },
            booked.PatientId);

        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        Assert.Equal(["CANCELLED"], await StatusOf(booked));
    }

    [Fact]
    public async Task Messages_ReachThePatientsTheDoctorTheClinicAndTheAdminOnce()
    {
        var sessionId = await CreateSession(Today.AddDays(1));
        Booked[] booked = [await Book(sessionId, 0), await Book(sessionId, 1), await Book(sessionId, 2)];
        await SaveStaff(UserRole.Doctor, "doctor@example.com");
        await SaveStaff(UserRole.RootAdmin, "admin@example.com");
        await _database.GetCollection<BsonDocument>("doctors").UpdateOneAsync(
            new BsonDocument(), Builders<BsonDocument>.Update.Set("contactNumber", "+916000000009"), cancellationToken: Cancel);
        using var cancelled = await CancelSession(sessionId);

        // This patient was faster than the message, which is then out of date.
        using var declined = await Send(HttpMethod.Post, $"bookings/{booked[2].Id}/cancel", UserRole.Patient, patient: booked[2].PatientId);
        Assert.Equal(HttpStatusCode.OK, declined.StatusCode);
        await using var worker = new TestWorker(_shared, _name, planner: typeof(BookingConfirmedPlanner));
        await worker.StartAsync();
        await Eventually.IsTrue(() => worker.OutboxIsAll("SENT"));

        // The outbox says SENT when the event is in the queue, so the messages come a moment later.
        await Eventually.IsTrue(async () => (await Sent(worker, "schedule_changed")).Count == 4 && (await Sent(worker, "schedule_changed_summary")).Count == 5);
        var toPatients = await Sent(worker, "schedule_changed");
        foreach (var one in booked.Take(2))
        {
            Assert.Equal(2, toPatients.Count(message => message["text"].AsString.Contains(BookingData.LinkTokenOf(one.Id), StringComparison.Ordinal)));
        }

        Assert.All(toPatients, message => Assert.Contains("25 Dec 2026", message["text"].AsString, StringComparison.Ordinal));
        Assert.Contains(toPatients, message => message["text"].AsString.Contains("6:15 PM", StringComparison.Ordinal));
        var summary = await Sent(worker, "schedule_changed_summary");
        Assert.Equal(["EMAIL", "EMAIL", "EMAIL", "SMS", "SMS"], summary.Select(message => message["channel"].AsString).Order(StringComparer.Ordinal));
        Assert.Single(summary, message => message["to"] == "doctor@example.com");
        Assert.Single(summary, message => message["to"] == "+916000000009");
        Assert.Single(summary, message => message["to"] == "admin@example.com");
        Assert.All(summary, message =>
        {
            Assert.Contains("25 Dec 2026, 6:00 PM. Sessions: 1. Bookings that need a new time: 3.", message["text"].AsString, StringComparison.Ordinal);
            Assert.DoesNotContain(BookingData.PatientName, message.ToJson(), StringComparison.Ordinal);
            Assert.DoesNotContain("token", message["text"].AsString, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Messages_AboutManySessions_AreOneSummaryWithoutAPhoneNumberOfTheDoctor()
    {
        using var pattern = await SetPattern("18:00", "19:00");
        await Book(await SessionOn(Today.AddDays(3)), 0);
        await SaveStaff(UserRole.Doctor, "doctor@example.com");
        using var changed = await Send(HttpMethod.Put, $"affiliations/{_linkId}/templates", body: Array.Empty<object>());
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        await using var worker = new TestWorker(_shared, _name, planner: typeof(BookingConfirmedPlanner));
        await worker.StartAsync();

        // The clinic gets an SMS and an email, and the doctor an email.
        await Eventually.IsTrue(async () => (await Sent(worker, "schedule_changed_summary")).Count == 3);
        Assert.All(await Sent(worker, "schedule_changed_summary"), message => Assert.Contains(
            "24 Dec 2026 to 23 Jan 2027. Sessions: 31. Bookings that need a new time: 1.", message["text"].AsString, StringComparison.Ordinal));
    }

    private static IEnumerable<string> HistoryOf(BsonDocument booking) =>
        booking["statusHistory"].AsBsonArray.Select(change => change["status"].AsString);

    private static async Task<JsonElement> Read(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private static string Text(DateOnly date) => date.ToString("yyyy-MM-dd", null);

    private static async Task<List<BsonDocument>> Sent(TestWorker worker, string template) =>
        [.. (await worker.All("fakeMessages")).Where(message => message["template"] == template)];

    private void PassUntil(DateOnly date, string time) =>
        _time.Pass(IndiaTime.ToUtc(date, TimeOnly.ParseExact(time, "HH:mm", null)) - _time.GetUtcNow().UtcDateTime);

    /// <summary>From 6 pm, with 8 visits of 15 minutes.</summary>
    private Task<string> CreateSession(DateOnly date) => CreateSession(date, startHour: 18, startMinute: 0, minutes: 120);

    private Task<string> CreateSession(DateOnly date, int startHour) => CreateSession(date, startHour, startMinute: 0, minutes: 30);

    private async Task<string> CreateSession(DateOnly date, int startHour, int startMinute, int minutes)
    {
        var start = new TimeOnly(startHour, startMinute);
        using var response = await PostSession(date, start.ToString("HH:mm", null), start.AddMinutes(minutes).ToString("HH:mm", null));
        return (await Read(response, HttpStatusCode.Created)).GetProperty("id").GetString()!;
    }

    private Task<HttpResponseMessage> PostSession(DateOnly date, string start, string end) => Send(HttpMethod.Post, "sessions", body: new
    {
        affiliationId = _linkId,
        startAt = IndiaTime.ToUtc(date, TimeOnly.ParseExact(start, "HH:mm", null)),
        endAt = IndiaTime.ToUtc(date, TimeOnly.ParseExact(end, "HH:mm", null)),
        mode = "SLOT",
        slotMinutes = 15,
    });

    private Task<HttpResponseMessage> SetPattern(string start, string end) => Send(
        HttpMethod.Put,
        $"affiliations/{_linkId}/templates",
        body: Enumerable.Range(1, 7).Select(weekday => new { weekday, startTime = start, endTime = end, slotMinutes = 15, validFrom = Text(Today) }));

    private Task<HttpResponseMessage> DayOff(HttpMethod method, DateOnly date) => Send(method, $"affiliations/{_linkId}/days-off/{Text(date)}");

    private Task<HttpResponseMessage> CancelSession(string id, UserRole role = UserRole.Doctor) =>
        Send(HttpMethod.Post, $"sessions/{id}/cancel", role);

    private async Task<(int Affected, bool CanChange)> Preview(string id)
    {
        var preview = await Read(await Send(HttpMethod.Get, $"sessions/{id}/change-preview"));
        return (preview.GetProperty("affectedBookings").GetInt32(), preview.GetProperty("canChange").GetBoolean());
    }

    private Task<HttpResponseMessage> Move(string bookingId, string status, bool undo = false) =>
        Send(HttpMethod.Post, $"bookings/{bookingId}/status", UserRole.FrontDesk, new { status, undo });

    private async Task<string> NewPatient()
    {
        var id = EntityId.New();
        await BookingData.SavePatient(_database, id);
        return id;
    }

    private async Task<Booked> Book(string sessionId, int slot)
    {
        var (slotId, token) = await Held(await SlotOf(sessionId, slot));
        var patientId = await NewPatient();
        using var response = await Confirm(slotId, token, patientId);
        return new Booked((await Read(response, HttpStatusCode.Created)).GetProperty("id").GetString()!, slotId, patientId);
    }

    private Task<HttpResponseMessage> Hold(string slotId) => _client.PostAsync(new Uri($"/api/v1/slots/{slotId}/hold", UriKind.Relative), content: null, Cancel);

    private async Task<(string SlotId, string Token)> Held(string slotId)
    {
        using var response = await Hold(slotId);
        return (slotId, (await Read(response)).GetProperty("holdToken").GetString()!);
    }

    private Task<HttpResponseMessage> Confirm(string slotId, string holdToken, string patientId) => Send(
        HttpMethod.Post, "bookings", UserRole.Patient, new { slotId, holdToken, bookingFor = "SELF" }, patientId, Guid.NewGuid().ToString());

    private async Task<HttpResponseMessage> Send(
        HttpMethod method, string path, UserRole role = UserRole.Doctor, object? body = null, string? patient = null, string? key = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/v1/{path}") { Content = body is null ? null : JsonContent.Create(body) };
        var scope = role switch
        {
            UserRole.Doctor => StaffScope.OfDoctor(_doctor.DoctorId),
            UserRole.Patient => null,
            _ => StaffScope.OfClinic(_doctor.ClinicId),
        };

        // The check of a token uses the real clock.
        var tokens = new AccessTokens(_api.Services.GetRequiredService<IOptions<JwtOptions>>(), TimeProvider.System);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", tokens.Issue(patient ?? (_doctor with { Role = role }).UserId, role, scope).Token);
        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        return await _client.SendAsync(request, Cancel);
    }

    private Task SaveStaff(UserRole role, string email) => _database.GetCollection<StaffUserDocument>(StaffUserDocument.Collection).InsertOneAsync(
        new StaffUserDocument
        {
            Id = ObjectId.Parse(EntityId.New()),
            Email = email,
            Role = role,
            PasswordHash = "accepted",
            DoctorId = role == UserRole.Doctor ? ObjectId.Parse(_doctor.DoctorId) : null,
            Permissions = [],
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        },
        cancellationToken: Cancel);

    /// <summary>With a rule that no document passes, every write to the collection fails.</summary>
    private Task Validate(string collection, BsonDocument validator) => _database.RunCommandAsync<BsonDocument>(
        new BsonDocument { ["collMod"] = collection, ["validator"] = validator }, cancellationToken: Cancel);

    private async Task<string> SlotOf(string sessionId, int index) => (await All("slots"))
        .Where(slot => slot["sessionId"].ToString() == sessionId)
        .OrderBy(slot => slot["startAt"].ToUniversalTime()).ElementAt(index)["_id"].ToString()!;

    private async Task<List<BsonDocument>> SessionsOn(DateOnly date) =>
        [.. (await All("sessions")).Where(session => session["serviceDate"] == Text(date))];

    private async Task<string> SessionOn(DateOnly date) => Assert.Single(await SessionsOn(date))["_id"].ToString()!;

    private async Task<string[]> StatusOf(params Booked[] booked)
    {
        var all = (await All("bookings")).ToDictionary(booking => booking["_id"].ToString()!, booking => booking["status"].AsString);
        return [.. booked.Select(one => all[one.Id])];
    }

    /// <summary>What the events about changed schedules hold.</summary>
    private async Task<List<BsonDocument>> Changes() =>
        [.. (await All("outbox")).Where(sent => sent["type"] == "SCHEDULE_CHANGED").Select(sent => sent["payload"].AsBsonDocument)];

    private async Task<string> Snapshot()
    {
        var all = new List<string>();
        foreach (var collection in Changed)
        {
            all.AddRange((await All(collection)).Select(record => $"{collection} {record.ToJson()}").Order(StringComparer.Ordinal));
        }

        return string.Join('\n', all);
    }

    private async Task<BsonDocument> One(string collection, string id) =>
        Assert.Single(await All(collection), record => record["_id"].ToString() == id);

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(new BsonDocument()).ToListAsync(Cancel);

    private sealed record Booked(string Id, string SlotId, string PatientId);
}
