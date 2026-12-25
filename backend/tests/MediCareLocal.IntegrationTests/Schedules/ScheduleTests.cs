using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.IntegrationTests.Auth;
using MediCareLocal.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MediCareLocal.IntegrationTests.Schedules;

/// <summary>QA-BOOK-01, through HTTP and with the real database. One doctor works at two clinics.</summary>
public sealed class ScheduleTests : IAsyncLifetime
{
    private const int DaysCreated = 31;

    private readonly ApiFactory _api;
    private readonly ServiceProvider _worker;

    /// <summary>The clock of the worker. The API has the real one.</summary>
    private readonly ShiftedTime _time = new();
    private HttpClient _client = null!;
    private IMongoDatabase _database = null!;
    private string _doctorId = null!;
    private string _doctor = null!;
    private Clinic _first = null!;
    private Clinic _second = null!;

    public ScheduleTests(SharedDependencies shared)
    {
        var settings = shared.Settings;
        settings["Mongo:Database"] = $"test-{Guid.NewGuid():N}";
        settings["RateLimits:schedule:Requests"] = "1000";
        _api = new ApiFactory(settings);
        _worker = new ServiceCollection()
            .AddSingleton<TimeProvider>(_time)
            .AddSingleton<ILogger<ScheduleFiller>, FailingLogger>()
            .AddLogging(logging => logging.ClearProviders())
            .AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .AddWorkerUseCases()
            .AddScoped<ICaller, TestDatabase.TestCaller>()
            .BuildServiceProvider(validateScopes: true);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private DateOnly Today => IndiaTime.DateOf(_time.GetUtcNow().UtcDateTime);

    public async ValueTask InitializeAsync()
    {
        _client = _api.CreateClient();
        _database = _api.Services.GetRequiredService<IMongoDatabase>();
        _doctorId = await SaveDoctor();
        _doctor = Token(UserRole.Doctor, StaffScope.OfDoctor(_doctorId));
        _first = await SaveClinic("First Clinic");
        _second = await SaveClinic("Second Clinic");
    }

    public async ValueTask DisposeAsync()
    {
        await _database.Client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName, CancellationToken.None);
        _client.Dispose();
        await _worker.DisposeAsync();
        await _api.DisposeAsync();
    }

    [Fact]
    public async Task Create_ThreeHoursOfFifteenMinutes_HasTwelveSlots()
    {
        var date = Today.AddDays(3);

        using var response = await Create(_first, date, "18:00", "21:00");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal(_first.LinkId, answer.GetProperty("affiliationId").GetString());
        Assert.Equal(_first.Id, answer.GetProperty("clinicId").GetString());
        Assert.Equal(_doctorId, answer.GetProperty("doctorId").GetString());
        Assert.Equal(Text(date), answer.GetProperty("serviceDate").GetString());
        Assert.Equal("SLOT", answer.GetProperty("mode").GetString());
        Assert.Equal("OPEN", answer.GetProperty("status").GetString());
        Assert.Equal(0, answer.GetProperty("bookedCount").GetInt32());
        var session = Assert.Single(await All("sessions"));
        Assert.Equal("SLOT", session["mode"].AsString);
        Assert.False(session["fromPattern"].AsBoolean);
        var slots = (await All("slots")).OrderBy(slot => slot["startAt"].ToUniversalTime()).ToList();
        Assert.Equal(12, slots.Count);
        Assert.Equal(IndiaTime.ToUtc(date, new TimeOnly(18, 0)), slots[0]["startAt"].ToUniversalTime());
        Assert.Equal(IndiaTime.ToUtc(date, new TimeOnly(21, 0)), slots[^1]["endAt"].ToUniversalTime());
        Assert.All(slots, slot => Assert.True(
            slot["status"] == "OPEN" && slot["sessionId"] == session["_id"] && slot["serviceDate"] == Text(date)
            && slot["clinicId"].ToString() == _first.Id && slot["doctorId"].ToString() == _doctorId));
        Assert.Contains(await All("auditLogs"), entry => entry["action"] == "SESSION_CREATED" && entry["entityId"] == session["_id"]);
    }

    [Fact]
    public async Task Create_ThatOverlapsAtAnotherClinic_IsRefusedWithoutSayingWhere()
    {
        var date = Today.AddDays(3);
        using var saved = await Create(_first, date, "18:00", "18:30");

        using var response = await Create(_second, date, "18:15", "18:45", token: _second.Admin);

        var error = await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "SCHEDULE_OVERLAP");
        Assert.DoesNotContain(_first.Id, error.ToString(), StringComparison.Ordinal);
        Assert.Single(await All("sessions"));
        using var after = await Create(_second, date, "18:30", "19:00");
        Assert.Equal(HttpStatusCode.Created, after.StatusCode);
    }

    [Fact]
    public async Task Create_OverlappingAtTwoClinicsAtOnce_SavesOnlyOne()
    {
        for (var round = 0; round < 10; round++)
        {
            var date = Today.AddDays(3 + round);
            var start = new TaskCompletionSource();

            // Different starts, so that the unique index cannot be what stops the second one.
            var requests = Enumerable.Range(0, 6).Select(async i =>
            {
                await start.Task;
                return await Create(i % 2 == 0 ? _first : _second, date, $"18:0{i}", $"19:0{i}");
            }).ToArray();
            start.SetResult();
            var answers = await Task.WhenAll(requests);

            Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.Created);
            Assert.Equal(5, answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict));
            Assert.Single(await All("sessions"), session => session["serviceDate"] == Text(date));
            Assert.Equal(4, (await All("slots")).Count(slot => slot["serviceDate"] == Text(date)));
        }
    }

    [Theory]
    [InlineData("mode", "TOKEN")]
    [InlineData("slotMinutes", null)]
    [InlineData("slotMinutes", 4)]
    [InlineData("slotMinutes", 121)]
    [InlineData("startAt", "2020-01-01T10:00:00Z")]
    [InlineData("startAt", "2990-01-01T10:00:00Z")]
    [InlineData("endAt", "2020-01-01T10:00:00Z")]
    [InlineData("endAt", "2990-01-01T10:00:00Z")]
    [InlineData("startAt", "9999-12-31T23:00:00Z")]
    [InlineData("endAt", "9999-12-31T23:00:00Z")]
    public async Task Create_WithAWrongField_NamesItAndSavesNothing(string field, object? value)
    {
        var input = SessionInput(_first, Today.AddDays(3), "18:00", "21:00");
        input[field] = value;

        using var response = await Send(HttpMethod.Post, "/sessions", _doctor, input);

        await AssertField(response, field);
        Assert.Empty(await All("sessions"));
    }

    [Theory]
    [InlineData("affiliations", "status", "REQUESTED")]
    [InlineData("affiliations", "status", "ENDED")]
    [InlineData("clinics", "status", "SUSPENDED")]
    [InlineData("doctors", "verificationStatus", "SUSPENDED")]
    [InlineData("doctors", "verificationStatus", "CLOSED")]
    public async Task Schedule_WhenTheLinkTheClinicOrTheDoctorIsNotActive_CannotChange(string collection, string field, string status)
    {
        await _database.GetCollection<BsonDocument>(collection).UpdateManyAsync(
            FilterDefinition<BsonDocument>.Empty, Builders<BsonDocument>.Update.Set(field, status), cancellationToken: Cancel);

        using var session = await Create(_first, Today.AddDays(3), "18:00", "21:00");
        using var pattern = await SetPattern(_first, EveryDay("18:00", "21:00"));
        using var dayOff = await DayOff(_first, HttpMethod.Put, Today.AddDays(3));

        await ApiErrorTests.ReadError(session, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        await ApiErrorTests.ReadError(pattern, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        await ApiErrorTests.ReadError(dayOff, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Empty(await All("sessions"));
        Assert.Empty(await All("daysOff"));
    }

    [Fact]
    public async Task Pattern_CreatesThirtyDaysAheadAndCanBeRead()
    {
        using var response = await SetPattern(_first, EveryDay("23:00", "23:30"));

        var saved = await Read(response);
        Assert.Equal(7, saved.GetArrayLength());
        Assert.Equal("23:00", saved[0].GetProperty("startTime").GetString());
        Assert.Equal(saved.ToString(), (await Read(await Send(HttpMethod.Get, $"/affiliations/{_first.LinkId}/templates", _first.FrontDesk))).ToString());
        var sessions = await All("sessions");
        Assert.InRange(sessions.Count, DaysCreated - 1, DaysCreated);
        Assert.Contains(sessions, session => session["serviceDate"] == Text(Today.AddDays(30)));
        Assert.Equal(sessions.Count * 2, (await All("slots")).Count);
        Assert.Contains(await All("auditLogs"), entry => entry["action"] == "WEEKLY_PATTERN_SET" && entry["entityId"].ToString() == _first.LinkId);
    }

    [Fact]
    public async Task Pattern_ThatOverlapsTheOneOfAnotherClinic_IsRefused()
    {
        using var saved = await SetPattern(_first, Weekly(1, "18:00", "21:00"));

        using var response = await SetPattern(_second, Weekly(1, "20:00", "22:00"));

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "SCHEDULE_OVERLAP");
        Assert.DoesNotContain(await All("sessionTemplates"), template => template["affiliationId"].ToString() == _second.LinkId);
        using var free = await SetPattern(_second, Weekly(1, "21:00", "22:00"));
        Assert.Equal(HttpStatusCode.OK, free.StatusCode);
    }

    [Fact]
    public async Task Pattern_OverlappingAtTwoClinicsAtOnce_SavesOnlyOne()
    {
        for (var round = 0; round < 5; round++)
        {
            var weekday = round + 1;
            var answers = await Task.WhenAll(
                SetPattern(_first, Weekly(weekday, "18:00", "21:00")), SetPattern(_second, Weekly(weekday, "18:10", "21:10")));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], answers.Select(answer => answer.StatusCode).Order());
            Assert.Single((await All("sessionTemplates")).Select(template => template["affiliationId"]).Distinct());
            using var clearFirst = await SetPattern(_first);
            using var clearSecond = await SetPattern(_second);
            Assert.DoesNotContain(await All("sessions"), session => session["status"] == "OPEN");
        }
    }

    [Fact]
    public async Task Create_OnADateThatAPatternWillHave_IsRefusedAlsoFarAhead()
    {
        using var saved = await SetPattern(_first, EveryDay("18:00", "21:00"));

        using var response = await Create(_second, Today.AddDays(90), "20:00", "22:00");

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "SCHEDULE_OVERLAP");
    }

    [Theory]
    [InlineData("weekday", 0)]
    [InlineData("weekday", 8)]
    [InlineData("startTime", "25:00")]
    [InlineData("startTime", "6 pm")]
    [InlineData("endTime", "17:00")]
    [InlineData("endTime", "18:10")]
    [InlineData("slotMinutes", 0)]
    [InlineData("validFrom", "9999-12-31")]
    [InlineData("validTo", "2025-12-31")]
    public async Task Pattern_WithAWrongField_NamesTheLineAndTheField(string field, object value)
    {
        var wrong = Weekly(2, "18:00", "21:00");
        wrong[field] = value;

        using var response = await SetPattern(_first, Weekly(1, "18:00", "21:00"), wrong);

        await AssertField(response, $"1.{field}");
        Assert.Empty(await All("sessionTemplates"));
    }

    [Theory]
    [InlineData("[null]", HttpStatusCode.UnprocessableEntity)]
    [InlineData("null", HttpStatusCode.BadRequest)]
    [InlineData("[{}]", HttpStatusCode.BadRequest)]
    [InlineData("{}", HttpStatusCode.BadRequest)]
    public async Task Pattern_ThatIsNoPattern_IsRefused(string body, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/affiliations/{_first.LinkId}/templates");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _doctor);
        request.Content = new StringContent(body, new MediaTypeHeaderValue("application/json"));

        using var response = await _client.SendAsync(request, Cancel);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Pattern_WhenItChanges_KeepsTheSameSessionsAndBlocksTheOthers()
    {
        using var saved = await SetPattern(_first, Weekly(1, "18:00", "21:00"), Weekly(2, "18:00", "21:00"));
        var before = await All("sessions");

        using var changed = await SetPattern(_first, Weekly(1, "18:00", "21:00"), Weekly(2, "17:00", "19:00"));

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var after = await All("sessions");
        var mondays = before.Where(session => DayOf(session) == DayOfWeek.Monday).ToList();
        Assert.Equal(mondays, after.Where(session => DayOf(session) == DayOfWeek.Monday));
        var old = after.Where(session => DayOf(session) == DayOfWeek.Tuesday && session["status"] == "CANCELLED").ToList();
        Assert.Equal(before.Count - mondays.Count, old.Count);
        Assert.All(old, session => Assert.Equal("PATTERN_CHANGED", session["cancelReason"].AsString));
        var oldIds = old.Select(session => session["_id"]).ToHashSet();
        Assert.All(await All("slots"), slot => Assert.Equal(oldIds.Contains(slot["sessionId"]) ? "BLOCKED" : "OPEN", slot["status"].AsString));
        Assert.Equal(old.Count, after.Count(session => DayOf(session) == DayOfWeek.Tuesday && session["status"] == "OPEN"));
    }

    [Fact]
    public async Task Pattern_ThatWouldCancelABookedSession_IsRefusedAndChangesNothing()
    {
        using var saved = await SetPattern(_first, EveryDay("18:00", "21:00"));
        var sessions = await All("sessions");
        await Book(sessions[^1]["_id"]);

        using var pattern = await SetPattern(_first);
        using var dayOff = await DayOff(_first, HttpMethod.Put, DateOf(sessions[^1]));

        await ApiErrorTests.ReadError(pattern, HttpStatusCode.Conflict, "SESSION_IN_USE");
        await ApiErrorTests.ReadError(dayOff, HttpStatusCode.Conflict, "SESSION_IN_USE");
        Assert.Equal(sessions, await All("sessions"));
        Assert.Equal(7, (await All("sessionTemplates")).Count);
        Assert.DoesNotContain(await All("slots"), slot => slot["status"] == "BLOCKED");
    }

    [Fact]
    public async Task DayOff_CancelsThatDateAtThisClinicOnly_AndRemovingItBringsThePatternBack()
    {
        var date = Today.AddDays(5);
        using var first = await SetPattern(_first, EveryDay("18:00", "19:00"));
        using var second = await SetPattern(_second, EveryDay("10:00", "11:00"));

        using var added = await DayOff(_first, HttpMethod.Put, date);
        using var again = await DayOff(_first, HttpMethod.Put, date);

        Assert.Equal(HttpStatusCode.NoContent, added.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.Equal([Text(date)], (await Read(await Send(HttpMethod.Get, $"/affiliations/{_first.LinkId}/days-off", _first.FrontDesk)))
            .EnumerateArray().Select(day => day.GetString()));
        var cancelled = Assert.Single(await All("sessions"), session => session["status"] == "CANCELLED");
        Assert.Equal((Text(date), _first.Id, "DAY_OFF"), (cancelled["serviceDate"].AsString, cancelled["clinicId"].ToString(), cancelled["cancelReason"].AsString));
        await Fill();
        Assert.DoesNotContain(await All("sessions"), session => IsOpen(session, _first, date));

        using var removed = await DayOff(_first, HttpMethod.Delete, date);
        using var removedAgain = await DayOff(_first, HttpMethod.Delete, date);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, removedAgain.StatusCode);
        Assert.Single(await All("sessions"), session => IsOpen(session, _first, date));
        Assert.Empty(await All("daysOff"));
    }

    [Fact]
    public async Task DayOff_WhenTheDoctorIsElsewhereByNow_CannotBeRemoved()
    {
        var date = Today.AddDays(5);
        using var pattern = await SetPattern(_first, EveryDay("18:00", "21:00"));
        using var added = await DayOff(_first, HttpMethod.Put, date);
        using var elsewhere = await Create(_second, date, "20:00", "22:00");
        Assert.Equal(HttpStatusCode.Created, elsewhere.StatusCode);

        using var response = await DayOff(_first, HttpMethod.Delete, date);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "SCHEDULE_OVERLAP");
        Assert.Single(await All("daysOff"));
    }

    [Theory]
    [InlineData("2020-01-01")]
    [InlineData("9999-12-31")]
    [InlineData("tomorrow")]
    public async Task DayOff_OnAWrongDate_IsRefused(string date)
    {
        using var response = await Send(HttpMethod.Put, $"/affiliations/{_first.LinkId}/days-off/{date}", _doctor);

        await AssertField(response, "date");
    }

    [Fact]
    public async Task Worker_AddsTheNextDayAndRunsTwiceSafely()
    {
        using var pattern = await SetPattern(_first, EveryDay("23:00", "23:30"));
        await Fill();
        var before = await All("sessions");

        _time.Shift = TimeSpan.FromDays(1);
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Fill()));
        await Fill();

        var added = Assert.Single(await All("sessions"), session => before.All(old => old["_id"] != session["_id"]));
        Assert.Equal(Text(Today.AddDays(30)), added["serviceDate"].AsString);
        Assert.Equal(2, (await All("slots")).Count(slot => slot["sessionId"] == added["_id"]));
        Assert.Equal(before.Count + 1, (await All("sessions")).Count);
    }

    [Fact]
    public async Task Create_ManySessionsOnOneDate_StopsAfterTen()
    {
        for (var i = 0; i < 10; i++)
        {
            using var saved = await Create(_first, Today.AddDays(3), $"{10 + i}:00", $"{10 + i}:15");
            Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        }

        using var response = await Create(_first, Today.AddDays(3), "21:00", "21:15");

        await AssertField(response, "startAt");
        using var elsewhere = await Create(_second, Today.AddDays(3), "21:00", "21:15");
        Assert.Equal(HttpStatusCode.Created, elsewhere.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Stopping_DuringASession_CancelsItAndBlocksItsSlots(bool byDayOff)
    {
        await SaveRunningSession();

        using var response = byDayOff
            ? await DayOff(_first, HttpMethod.Put, Today)
            : await Send(HttpMethod.Post, $"/doctor/affiliations/{_first.LinkId}/decision", _doctor, new { accept = false });

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal("CANCELLED", Assert.Single(await All("sessions"))["status"].AsString);
        Assert.Equal("BLOCKED", Assert.Single(await All("slots"))["status"].AsString);
    }

    [Fact]
    public async Task DayOff_WhileAPatientBooks_NeverCancelsABookedSession()
    {
        for (var round = 0; round < 10; round++)
        {
            var date = Today.AddDays(3 + round);
            using var saved = await Create(_first, date, "18:00", "21:00");
            var session = Assert.Single(await All("sessions"), session => session["serviceDate"] == Text(date));
            var slot = (await All("slots")).First(slot => slot["sessionId"] == session["_id"]);

            // The condition and the change in one command, as a booking does it.
            var booking = _database.GetCollection<BsonDocument>("slots").UpdateOneAsync(
                new BsonDocument { ["_id"] = slot["_id"], ["status"] = "OPEN" },
                Builders<BsonDocument>.Update.Set("status", "BOOKED"),
                cancellationToken: Cancel);
            using var dayOff = await DayOff(_first, HttpMethod.Put, date);
            var isBooked = (await booking).ModifiedCount == 1;

            Assert.Equal(isBooked ? HttpStatusCode.Conflict : HttpStatusCode.NoContent, dayOff.StatusCode);
            session = Assert.Single(await All("sessions"), session => session["serviceDate"] == Text(date));
            Assert.Equal(isBooked ? "OPEN" : "CANCELLED", session["status"].AsString);
        }
    }

    [Fact]
    public async Task Worker_LeavesOutASuspendedClinicAndAnEndedLink()
    {
        using var first = await SetPattern(_first, EveryDay("18:00", "19:00"));
        using var second = await SetPattern(_second, EveryDay("10:00", "11:00"));
        var before = await All("sessions");
        await _database.GetCollection<BsonDocument>("clinics").UpdateOneAsync(
            new BsonDocument("_id", ObjectId.Parse(_first.Id)), Builders<BsonDocument>.Update.Set("status", "SUSPENDED"), cancellationToken: Cancel);

        _time.Shift = TimeSpan.FromDays(1);
        await Fill();

        var added = Assert.Single(await All("sessions"), session => before.All(old => old["_id"] != session["_id"]));
        Assert.Equal(_second.Id, added["clinicId"].ToString());
        await _database.GetCollection<BsonDocument>("affiliations").UpdateOneAsync(
            new BsonDocument("_id", ObjectId.Parse(_second.LinkId)), Builders<BsonDocument>.Update.Set("status", "ENDED"), cancellationToken: Cancel);

        _time.Shift = TimeSpan.FromDays(2);
        await Fill();

        Assert.Equal(before.Count + 1, (await All("sessions")).Count);
    }

    [Fact]
    public async Task Worker_NeverBringsBackASessionThatWasCancelledByHand()
    {
        using var pattern = await SetPattern(_first, EveryDay("18:00", "19:00"));
        var session = (await All("sessions"))[^1];
        await _database.GetCollection<BsonDocument>("sessions").UpdateOneAsync(
            new BsonDocument("_id", session["_id"]),
            Builders<BsonDocument>.Update.Set("status", "CANCELLED").Set("cancelReason", "BY_HAND"),
            cancellationToken: Cancel);

        await Fill();
        using var again = await SetPattern(_first, EveryDay("18:00", "19:00"));

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.DoesNotContain(await All("sessions"), other => other["status"] == "OPEN" && other["startAt"] == session["startAt"]);
    }

    [Fact]
    public async Task Leaving_AClinic_EndsThePatternAndFreesTheTime()
    {
        using var first = await SetPattern(_first, EveryDay("18:00", "21:00"));
        using var dayOff = await DayOff(_first, HttpMethod.Put, Today.AddDays(5));
        var sessions = await All("sessions");
        var booked = sessions.First(session => session["status"] == "OPEN" && DateOf(session) > Today.AddDays(1));
        await Book(booked["_id"]);

        using var left = await Send(HttpMethod.Post, $"/doctor/affiliations/{_first.LinkId}/decision", _doctor, new { accept = false });

        Assert.Equal(HttpStatusCode.OK, left.StatusCode);
        Assert.Empty(await All("sessionTemplates"));
        Assert.Empty(await All("daysOff"));
        Assert.Contains(await All("auditLogs"), entry => entry["action"] == "SCHEDULE_ENDED" && entry["entityId"].ToString() == _first.LinkId);
        Assert.Equal(booked["_id"], Assert.Single(await All("sessions"), session => session["status"] == "OPEN" && DateOf(session) > Today)["_id"]);
        using var elsewhere = await Create(_second, DateOf(booked).AddDays(1), "18:00", "21:00");
        Assert.Equal(HttpStatusCode.Created, elsewhere.StatusCode);
    }

    [Fact]
    public async Task List_HasTheIndiaDatesWithTheNumberOfBookings()
    {
        var date = Today.AddDays(3);
        using var early = await Create(_first, date, "00:05", "01:00");
        using var late = await Create(_second, date, "23:00", "23:59");
        using var next = await Create(_first, date.AddDays(1), "00:05", "01:00");
        await Book((await All("sessions")).Single(session => session["clinicId"].ToString() == _second.Id)["_id"]);

        var ofDoctor = await Read(await Send(HttpMethod.Get, $"/sessions?from={Text(date)}&to={Text(date)}", _doctor));
        var ofClinic = await Read(await Send(HttpMethod.Get, $"/sessions?from={Text(date)}&to={Text(date.AddDays(1))}", _first.FrontDesk));

        Assert.Equal([0, 1], ofDoctor.EnumerateArray().Select(session => session.GetProperty("bookedCount").GetInt32()));
        Assert.Equal([_first.Id, _second.Id], ofDoctor.EnumerateArray().Select(session => session.GetProperty("clinicId").GetString()));
        Assert.Equal([Text(date), Text(date.AddDays(1))], ofClinic.EnumerateArray().Select(session => session.GetProperty("serviceDate").GetString()));
    }

    [Theory]
    [InlineData("to=2027-01-01", "from")]
    [InlineData("from=2027-01-01", "to")]
    [InlineData("from=x&to=2027-01-01", "from")]
    [InlineData("from=2027-01-02&to=2027-01-01", "to")]
    [InlineData("from=2027-01-01&to=2027-03-04", "to")]
    [InlineData("from=0001-01-01&to=0001-01-02", "from")]
    [InlineData("from=9999-12-31&to=9999-12-31", "from")]
    public async Task List_OfAWrongPeriod_IsRefused(string query, string field)
    {
        using var response = await Send(HttpMethod.Get, $"/sessions?{query}", _doctor);

        await AssertField(response, field);
    }

    [Fact]
    public async Task ClinicDoctors_HaveTheLinkThatAScheduleNeeds()
    {
        var doctor = Assert.Single((await Read(await Send(HttpMethod.Get, "/clinic/doctors", _first.Admin))).EnumerateArray());

        Assert.Equal(_first.LinkId, doctor.GetProperty("affiliationId").GetString());
    }

    [Fact]
    public async Task FrontDesk_CannotChangeASchedule()
    {
        using var response = await Create(_first, Today.AddDays(3), "18:00", "21:00", token: _first.FrontDesk);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Database_RefusesTwoOpenSlotsOfADoctorAtOneTime()
    {
        using var saved = await Create(_first, Today.AddDays(3), "18:00", "18:15");
        var slots = _database.GetCollection<BsonDocument>("slots");
        var copy = (await All("slots"))[0];
        copy["clinicId"] = ObjectId.Parse(_second.Id);
        copy["_id"] = ObjectId.GenerateNewId();

        await Assert.ThrowsAsync<MongoWriteException>(() => slots.InsertOneAsync(copy, cancellationToken: Cancel));
        copy["status"] = "BLOCKED";
        await slots.InsertOneAsync(copy, cancellationToken: Cancel);

        using var indexes = await slots.Indexes.ListAsync(Cancel);
        Assert.DoesNotContain(await indexes.ToListAsync(Cancel), index => index.Contains("expireAfterSeconds"));
    }

    private static async Task AssertField(HttpResponseMessage response, string field)
    {
        var error = await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Equal([field], error.GetProperty("fields").EnumerateObject().Select(property => property.Name));
    }

    private static async Task<JsonElement> Read(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        }
    }

    private static string Text(DateOnly date) => date.ToString("yyyy-MM-dd", null);

    private static DateOnly DateOf(BsonDocument session) => DateOnly.ParseExact(session["serviceDate"].AsString, "yyyy-MM-dd", null);

    private static DayOfWeek DayOf(BsonDocument session) => DateOf(session).DayOfWeek;

    private static bool IsOpen(BsonDocument session, Clinic clinic, DateOnly date) =>
        session["status"] == "OPEN" && session["clinicId"].ToString() == clinic.Id && DateOf(session) == date;

    private static Dictionary<string, object?> Weekly(int weekday, string start, string end) => new()
    {
        ["weekday"] = weekday,
        ["startTime"] = start,
        ["endTime"] = end,
        ["slotMinutes"] = 15,
        ["validFrom"] = "2026-01-01",
    };

    private static Dictionary<string, object?>[] EveryDay(string start, string end) =>
        [.. Enumerable.Range(1, 7).Select(day => Weekly(day, start, end))];

    private static Dictionary<string, object?> SessionInput(Clinic clinic, DateOnly date, string start, string end) => new()
    {
        ["affiliationId"] = clinic.LinkId,
        ["startAt"] = $"{Text(date)}T{start}:00+05:30",
        ["endAt"] = $"{Text(date)}T{end}:00+05:30",
        ["mode"] = "SLOT",
        ["slotMinutes"] = 15,
    };

    private Task<HttpResponseMessage> Create(Clinic clinic, DateOnly date, string start, string end, string? token = null) =>
        Send(HttpMethod.Post, "/sessions", token ?? _doctor, SessionInput(clinic, date, start, end));

    private Task<HttpResponseMessage> SetPattern(Clinic clinic, params Dictionary<string, object?>[] templates) =>
        Send(HttpMethod.Put, $"/affiliations/{clinic.LinkId}/templates", clinic.Admin, templates);

    private Task<HttpResponseMessage> DayOff(Clinic clinic, HttpMethod method, DateOnly date) =>
        Send(method, $"/affiliations/{clinic.LinkId}/days-off/{Text(date)}", _doctor);

    /// <summary>A session of the first clinic with one slot, that is on now.</summary>
    private async Task SaveRunningSession()
    {
        using var saved = await Create(_first, Today.AddDays(1), "18:00", "18:15");
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        var start = IndiaTime.ToUtc(Today, TimeOnly.MinValue);
        var move = Builders<BsonDocument>.Update
            .Set("serviceDate", Text(Today)).Set("startAt", start).Set("endAt", start.AddDays(1));
        await _database.GetCollection<BsonDocument>("sessions").UpdateOneAsync(FilterDefinition<BsonDocument>.Empty, move, cancellationToken: Cancel);
        await _database.GetCollection<BsonDocument>("slots").UpdateOneAsync(FilterDefinition<BsonDocument>.Empty, move, cancellationToken: Cancel);
    }

    /// <summary>One round of the worker.</summary>
    private async Task Fill()
    {
        using var filler = ActivatorUtilities.CreateInstance<ScheduleFiller>(_worker);
        await filler.FillAllAsync(Cancel);
    }

    private Task Book(BsonValue sessionId) => _database.GetCollection<BsonDocument>("slots").UpdateOneAsync(
        new BsonDocument("sessionId", sessionId), Builders<BsonDocument>.Update.Set("status", "BOOKED"), cancellationToken: Cancel);

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, string token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/v1{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = body is null ? null : JsonContent.Create(body);
        return await _client.SendAsync(request, Cancel);
    }

    private string Token(UserRole role, StaffScope scope) =>
        _api.Services.GetRequiredService<IAccessTokens>().Issue(EntityId.New(), role, scope).Token;

    private Task<List<BsonDocument>> All(string collection) => _database.GetCollection<BsonDocument>(collection)
        .Find(FilterDefinition<BsonDocument>.Empty).SortBy(record => record["_id"]).ToListAsync(Cancel);

    private async Task<string> SaveDoctor()
    {
        var id = EntityId.New();
        await _database.GetCollection<DoctorDocument>(DoctorDocument.Collection).InsertOneAsync(
            new DoctorDocument
            {
                Id = ObjectId.Parse(id),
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
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            },
            cancellationToken: Cancel);
        return id;
    }

    private async Task<Clinic> SaveClinic(string name)
    {
        var id = EntityId.New();
        await _database.GetCollection<ClinicDocument>(ClinicDocument.Collection).InsertOneAsync(
            new ClinicDocument
            {
                Id = ObjectId.Parse(id),
                Name = name,
                Slug = name,
                Email = $"{id}@example.com",
                Phone = "+916000000001",
                Address = new ClinicAddress("1 Example Road", null, "Kolkata", "Kolkata", "West Bengal"),
                PinCode = "700091",
                Location = GeoJson.Point(GeoJson.Geographic(88.41, 22.58)),
                ServiceRadiusKm = 5,
                OpeningHours = [],
                Languages = [],
                Facilities = [],
                Status = ClinicStatus.Active,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            },
            cancellationToken: Cancel);
        var linkId = EntityId.New();
        await _database.GetCollection<AffiliationDocument>(AffiliationDocument.Collection).InsertOneAsync(
            new AffiliationDocument
            {
                Id = ObjectId.Parse(linkId),
                ClinicId = ObjectId.Parse(id),
                DoctorId = ObjectId.Parse(_doctorId),
                Status = AffiliationStatus.Active,
                RequestedBy = ObjectId.Parse(EntityId.New()),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            },
            cancellationToken: Cancel);
        return new Clinic(id, linkId, Token(UserRole.ClinicAdmin, StaffScope.OfClinic(id)), Token(UserRole.FrontDesk, StaffScope.OfClinic(id)));
    }

    /// <summary>The worker goes on after an error and logs it. Here that is a failed test.</summary>
    private sealed class FailingLogger : ILogger<ScheduleFiller>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            throw new InvalidOperationException(formatter(state, exception), exception);
    }

    private sealed record Clinic(string Id, string LinkId, string Admin, string FrontDesk);
}
