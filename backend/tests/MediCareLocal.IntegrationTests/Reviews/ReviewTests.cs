using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Bookings;
using MediCareLocal.IntegrationTests.Access;
using MediCareLocal.IntegrationTests.Bookings;
using MediCareLocal.IntegrationTests.Notifications;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Reviews;

/// <summary>QA-REV-01, through HTTP and with the real database.</summary>
public sealed class ReviewTests : IAsyncLifetime
{
    private const string Script = "<script>alert('hi')</script> & <b>good</b>";

    private static readonly string[] Links = ["bookingId", "patientId", "doctorId", "clinicId"];

    private readonly SharedDependencies _shared;
    private readonly string _name = TestWorker.NewName();
    private readonly ApiFactory _api;
    private readonly TenantOwner _patient = TenantOwner.New(UserRole.Patient);
    private HttpClient _client = null!;
    private IMongoDatabase _database = null!;

    public ReviewTests(SharedDependencies shared)
    {
        _shared = shared;
        var settings = shared.Settings;
        settings["Mongo:Database"] = _name;
        _api = new ApiFactory(settings);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _client = _api.CreateClient(new() { HandleCookies = false });
        _database = _api.Services.GetRequiredService<IMongoDatabase>();
        await TenantCases.SaveActiveLink(_database, _patient);
        await BookingData.SavePatient(_database, _patient.PatientId, phone: BookingData.PatientPhone);
        await TenantCases.SaveConsent(_database, _patient, ConsentPurposes.PublicReview);
    }

    public async ValueTask DisposeAsync()
    {
        await _database.Client.DropDatabaseAsync(_name, CancellationToken.None);
        _client.Dispose();
        await _api.DisposeAsync();
    }

    [Fact]
    public async Task Submit_SavesReviewTotalsEventAndAuditTogether()
    {
        var booking = await Done();

        using var response = await Submit(booking, 4, "  Kind doctor\nand short waiting  ");

        var answer = await Read(response, HttpStatusCode.Created);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("Kind doctor\nand short waiting", answer.GetProperty("text").GetString());
        Assert.Equal("Meena D.", answer.GetProperty("author").GetString());
        Assert.True(answer.GetProperty("visible").GetBoolean());
        Assert.Equal(JsonValueKind.Null, answer.GetProperty("reply").ValueKind);

        var review = Assert.Single(await All("reviews"));
        Assert.Equal(
            [
                "_id", "authorDisplayName", "bookingId", "clinicId", "createdAt", "doctorId", "hiddenAt", "hiddenBy", "patientId", "rating",
                "reply", "schemaVersion", "text", "textRemovedAt", "updatedAt", "visible",
            ],
            review.Names.Order(StringComparer.Ordinal));
        Assert.Equal(answer.GetProperty("id").GetString(), review["_id"].ToString());
        Assert.Equal(
            [booking.Id, booking.PatientId, booking.DoctorId, booking.ClinicId],
            Links.Select(field => review[field].AsObjectId));
        await AssertTotals(sum: 4, count: 1, score: 4);

        var sent = Assert.Single(await All("outbox"));
        Assert.Equal("REVIEW_POSTED", sent["type"].AsString);
        Assert.Equal(new BsonDocument("bookingId", booking.Id), sent["payload"].AsBsonDocument);
        var audits = (await All("auditLogs")).Where(entry => entry["actorId"].ToString() == _patient.PatientId).ToList();
        Assert.Equal(["REVIEW_POSTED", "DOCTOR_RATED"], audits.Select(entry => entry["action"].AsString));
        Assert.DoesNotContain("Kind doctor", audits.ToJson() + sent.ToJson(), StringComparison.Ordinal);
    }

    /// <summary>It is stored and returned as it was typed, as JSON that a browser never reads as a page. The page escapes it.</summary>
    [Fact]
    public async Task Submit_ScriptText_StaysPlainText()
    {
        using var response = await Submit(await Done(), 1, Script);

        var body = await response.Content.ReadAsStringAsync(Cancel);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Script, JsonDocument.Parse(body).RootElement.GetProperty("text").GetString());
        Assert.Equal(Script, Assert.Single(await All("reviews"))["text"].AsString);
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed)]
    [InlineData(BookingStatus.Waiting)]
    [InlineData(BookingStatus.InProgress)]
    [InlineData(BookingStatus.NoShow)]
    [InlineData(BookingStatus.Cancelled)]
    [InlineData(BookingStatus.NeedsReschedule)]
    [InlineData(BookingStatus.Rescheduled)]
    public async Task Submit_ForAVisitThatIsNotDone_IsRefused(BookingStatus status)
    {
        using var response = await Submit(await Save(status), 5);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "REVIEW_NOT_ALLOWED");
        await AssertNothingSaved();
    }

    [Fact]
    public async Task Submit_AfterThirtyDays_IsRefused()
    {
        var booking = await Done(DateTime.UtcNow.AddDays(-30).AddMinutes(-1));
        var last = await Done(DateTime.UtcNow.AddDays(-30).AddMinutes(1));

        using var late = await Submit(booking, 5);
        await ApiErrorTests.ReadError(late, HttpStatusCode.Conflict, "REVIEW_NOT_ALLOWED");
        await AssertNothingSaved();

        using var inTime = await Submit(last, 5);
        Assert.Equal(HttpStatusCode.Created, inTime.StatusCode);
    }

    /// <summary>Otherwise the review would stay after the front desk takes a wrong tap back.</summary>
    [Fact]
    public async Task Submit_WhileTheTapCanBeTakenBack_IsRefused()
    {
        using var response = await Submit(await Done(DateTime.UtcNow), 1);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "REVIEW_NOT_ALLOWED");
        await AssertNothingSaved();
    }

    [Fact]
    public async Task Submit_ForSomebodyElsesVisit_OrNone_Is404()
    {
        var stranger = _patient with { PatientId = EntityId.New() };
        await BookingData.SavePatient(_database, stranger.PatientId);
        await TenantCases.SaveConsent(_database, stranger, ConsentPurposes.PublicReview);
        var booking = await Done();

        using var other = await Submit(booking, 1, patient: stranger);
        using var unknown = await Send(HttpMethod.Post, $"bookings/{EntityId.New()}/review", new { rating = 1 });
        using var nonsense = await Send(HttpMethod.Post, "bookings/nonsense/review", new { rating = 1 });

        await ApiErrorTests.ReadError(other, HttpStatusCode.NotFound, "NOT_FOUND");
        await ApiErrorTests.ReadError(unknown, HttpStatusCode.NotFound, "NOT_FOUND");
        await ApiErrorTests.ReadError(nonsense, HttpStatusCode.NotFound, "NOT_FOUND");
        await AssertNothingSaved();
    }

    [Fact]
    public async Task Submit_Twice_IsRefused_AlsoWhenManyArriveAtOnce()
    {
        for (var round = 1; round <= 5; round++)
        {
            var booking = await Done();

            var answers = await AtOnce(Enumerable.Repeat(booking, 5), one => Submit(one, 3));
            using var again = await Submit(booking, 5);

            Assert.Equal(1, answers.Count(answer => answer.StatusCode == HttpStatusCode.Created));
            foreach (var refused in answers.Where(answer => answer.StatusCode != HttpStatusCode.Created))
            {
                await ApiErrorTests.ReadError(refused, HttpStatusCode.Conflict, "REVIEW_NOT_ALLOWED");
            }

            await ApiErrorTests.ReadError(again, HttpStatusCode.Conflict, "REVIEW_NOT_ALLOWED");
            Assert.Equal(round, (await All("reviews")).Count);
            await AssertTotals(sum: 3 * round, count: round, score: 3);
        }
    }

    /// <summary>The unique index is the second check of BR-6.</summary>
    [Fact]
    public async Task Database_RefusesASecondReviewOfOneVisit()
    {
        using var response = await Submit(await Done(), 5);
        var copy = Assert.Single(await All("reviews"));
        copy["_id"] = ObjectId.GenerateNewId();

        var refused = await Assert.ThrowsAsync<MongoWriteException>(() =>
            _database.GetCollection<BsonDocument>("reviews").InsertOneAsync(copy, cancellationToken: Cancel));

        Assert.Equal(ServerErrorCategory.DuplicateKey, refused.WriteError.Category);
    }

    [Fact]
    public async Task Submit_ManyPatientsOfOneDoctorAtOnce_AllCount()
    {
        var visits = new List<(TenantOwner Patient, BookingDocument Booking, int Rating)>();
        for (var i = 0; i < 20; i++)
        {
            var patient = _patient with { PatientId = EntityId.New() };
            await BookingData.SavePatient(_database, patient.PatientId);
            await TenantCases.SaveConsent(_database, patient, ConsentPurposes.PublicReview);
            visits.Add((patient, await Done(patient: patient), (i % 5) + 1));
        }

        var answers = await AtOnce(visits, visit => Submit(visit.Booking, visit.Rating, patient: visit.Patient));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.Created, answer.StatusCode));
        await AssertTotals(sum: 60, count: 20, score: 3);
    }

    /// <summary>BR-9: five average ratings, and then the own ones.</summary>
    [Fact]
    public async Task Submit_RanksWithTheAverageOfThePlatform()
    {
        var other = _patient with { DoctorId = EntityId.New(), ClinicId = EntityId.New() };
        await TenantCases.SaveActiveLink(_database, other);
        await _database.GetCollection<BsonDocument>("doctors").UpdateOneAsync(
            new BsonDocument("_id", ObjectId.Parse(other.DoctorId)),
            new BsonDocument("$set", new BsonDocument { ["ratingSum"] = 19, ["ratingCount"] = 9 }),
            cancellationToken: Cancel);

        using var response = await Submit(await Done(), 5);

        // The platform has 24 stars in 10 ratings.
        await AssertTotals(sum: 5, count: 1, score: ((5 * 2.4) + 5) / 6);
    }

    [Fact]
    public async Task Submit_WithoutTheConsent_IsRefused()
    {
        var booking = await Done();
        await Withdraw(ConsentPurposes.PublicReview);

        using var response = await Submit(booking, 5, "Good");

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "CONSENT_REQUIRED");
        await AssertNothingSaved();
    }

    [Theory]
    [InlineData(PatientStatus.Closed)]
    [InlineData(PatientStatus.Erased)]
    public async Task Submit_FromAnAccountThatIsNotActive_IsRefused(PatientStatus status)
    {
        var patient = _patient with { PatientId = EntityId.New() };
        await BookingData.SavePatient(_database, patient.PatientId, status);
        await TenantCases.SaveConsent(_database, patient, ConsentPurposes.PublicReview);

        using var response = await Submit(await Done(patient: patient), 5, patient: patient);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Forbidden, "FORBIDDEN");
        await AssertNothingSaved();
    }

    [Theory]
    [InlineData("""{ "rating": 0 }""", HttpStatusCode.UnprocessableEntity)]
    [InlineData("""{ "rating": 6 }""", HttpStatusCode.UnprocessableEntity)]
    [InlineData("""{ "rating": 4.5 }""", HttpStatusCode.BadRequest)]
    [InlineData("""{ "text": "Good" }""", HttpStatusCode.BadRequest)]
    [InlineData("""{ "rating": 5, "symptoms": "fever" }""", HttpStatusCode.BadRequest)]
    public async Task Submit_WithABodyThatIsNotInTheContract_IsRefused(string body, HttpStatusCode status)
    {
        var booking = await Done();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/bookings/{booking.Id}/review")
        {
            Content = new StringContent(body, System.Net.Http.Headers.MediaTypeHeaderValue.Parse("application/json")),
        };

        using var response = await SendAs(_patient, request);

        await ApiErrorTests.ReadError(response, status, "VALIDATION_FAILED");
        await AssertNothingSaved();
    }

    [Fact]
    public async Task Submit_AllowsATextOf1000Characters_AndNoMore()
    {
        using var tooLong = await Submit(await Done(), 5, new string('a', 1_001));
        using var longest = await Submit(await Done(), 5, new string('a', 1_000));
        using var none = await Submit(await Done(), 5, "   ");

        await ApiErrorTests.ReadError(tooLong, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Equal(HttpStatusCode.Created, longest.StatusCode);
        Assert.Equal("", (await Read(none, HttpStatusCode.Created)).GetProperty("text").GetString());
    }

    [Fact]
    public async Task Submit_WithoutALogin_OrAsStaff_IsRefused()
    {
        var booking = await Done();
        using var anonymous = await _client.PostAsJsonAsync($"/api/v1/bookings/{booking.Id}/review", new { rating = 5 }, Cancel);
        using var doctor = await Submit(booking, 5, patient: _patient with { Role = UserRole.Doctor });

        await ApiErrorTests.ReadError(anonymous, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        await ApiErrorTests.ReadError(doctor, HttpStatusCode.Forbidden, "FORBIDDEN");
        await AssertNothingSaved();
    }

    [Fact]
    public async Task MyBookings_SayWhichVisitsCanBeReviewed()
    {
        var open = await Done();
        var reviewed = await Done();
        var old = await Done(DateTime.UtcNow.AddDays(-31));
        var missed = await Save(BookingStatus.NoShow);
        using var review = await Submit(reviewed, 5);

        using var response = await Send(HttpMethod.Get, "bookings");

        var can = (await Read(response, HttpStatusCode.OK)).GetProperty("items").EnumerateArray()
            .ToDictionary(item => ObjectId.Parse(item.GetProperty("id").GetString()), item => item.GetProperty("canReview").GetBoolean());
        Assert.Equal([true, false, false, false], new[] { open, reviewed, old, missed }.Select(booking => can[booking.Id]));
    }

    [Theory]
    [InlineData(ConsentPurposes.PublicReview)]
    [InlineData(ConsentPurposes.AccountBooking)]
    public async Task Withdrawal_RemovesTextAndName_AndKeepsTheRating(string purpose)
    {
        await TenantCases.SaveConsent(_database, _patient, ConsentPurposes.AccountBooking);
        var other = _patient with { PatientId = EntityId.New() };
        await BookingData.SavePatient(_database, other.PatientId);
        await TenantCases.SaveConsent(_database, other, ConsentPurposes.PublicReview);
        using var first = await Submit(await Done(), 5, "Very good");
        using var second = await Submit(await Done(), 2);
        using var third = await Submit(await Done(patient: other), 1, "Of somebody else", other);

        await Withdraw(purpose);

        var reviews = await All("reviews");
        var own = reviews.Where(review => review["patientId"].ToString() == _patient.PatientId).ToList();
        Assert.Equal([5, 2], own.Select(review => review["rating"].AsInt32));
        Assert.All(own, review =>
        {
            Assert.True(review["text"].IsBsonNull);
            Assert.True(review["authorDisplayName"].IsBsonNull);
            Assert.True(review["visible"].AsBoolean);
        });
        Assert.Equal("Of somebody else", Assert.Single(reviews.Except(own))["text"].AsString);
        await AssertTotals(sum: 8, count: 3, score: 8.0 / 3);
        Assert.Equal(
            own.Select(review => review["_id"]),
            (await All("auditLogs")).Where(entry => entry["action"] == "REVIEW_TEXT_REMOVED").Select(entry => entry["entityId"]));
    }

    /// <summary>Whatever comes first, no text stays without the consent.</summary>
    [Fact]
    public async Task Withdrawal_WhileAReviewIsWritten_LeavesNoText()
    {
        for (var round = 0; round < 15; round++)
        {
            var patient = _patient with { PatientId = EntityId.New() };
            await BookingData.SavePatient(_database, patient.PatientId);
            await TenantCases.SaveConsent(_database, patient, ConsentPurposes.PublicReview);
            var booking = await Done(patient: patient);

            var review = Submit(booking, 5, "Good", patient);
            await Task.WhenAll(review, Withdraw(ConsentPurposes.PublicReview, patient));

            Assert.Contains((await review).StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
            Assert.DoesNotContain(await All("reviews"), stored => stored["patientId"].ToString() == patient.PatientId && !stored["text"].IsBsonNull);
        }
    }

    [Theory]
    [InlineData(false, "EMAIL", BookingData.PatientEmail)]
    [InlineData(true, "WHATSAPP", BookingData.PatientPhone)]
    public async Task ReviewLink_GoesToThePatientOnce(bool whatsapp, string channel, string to)
    {
        if (whatsapp)
        {
            await TenantCases.SaveConsent(_database, _patient, ConsentPurposes.WhatsappMessages);
        }

        var booking = await Done();
        await using var worker = await Worker();
        await worker.Confirm(booking.Id.ToString(), "REVIEW_REQUEST");
        await Eventually.IsTrue(async () => (await worker.All("fakeMessages")).Count == 1 && await worker.OutboxIsAll("SENT"));

        var message = Assert.Single(await worker.All("fakeMessages"));
        Assert.Equal((channel, to, "review_request"), (message["channel"].AsString, message["to"].AsString, message["template"].AsString));
        Assert.Contains($"/bookings?review={booking.Id}", message["text"].AsString, StringComparison.Ordinal);
        Assert.Contains("do not include medical details", message["text"].AsString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReviewLink_WhenWhatsappFails_GoesByEmailAndNeverBySms()
    {
        await TenantCases.SaveConsent(_database, _patient, ConsentPurposes.WhatsappMessages);
        var sms = new ScriptedSender(NotificationChannel.Sms);
        var whatsapp = new ScriptedSender(NotificationChannel.Whatsapp) { Answer = () => Task.FromResult(SendResult.Rejected("INVALID_NUMBER")) };
        var booking = await Done();
        await using var worker = new TestWorker(_shared, _name, sms, whatsapp: whatsapp);
        await worker.StartAsync();
        await worker.Confirm(booking.Id.ToString(), "REVIEW_REQUEST");
        await Eventually.IsTrue(async () => (await worker.All("notifications")).Exists(record => record["channel"] == "EMAIL" && record["status"] == "SENT"));

        var email = worker.Services.GetServices<INotificationSender>().OfType<ScriptedSender>().Single(sender => sender.Channel == NotificationChannel.Email);
        Assert.Equal(BookingData.PatientEmail, Assert.Single(email.Messages).To);
        Assert.Single(whatsapp.Messages);
        Assert.Empty(sms.Messages);
        Assert.DoesNotContain(await worker.All("notifications"), record => record["channel"] == "SMS");
    }

    [Fact]
    public async Task ReviewLink_WhenTheVisitIsReviewedBeforeTheEmailIsTriedAgain_IsNotSent()
    {
        await TenantCases.SaveConsent(_database, _patient, ConsentPurposes.WhatsappMessages);
        var sms = new ScriptedSender(NotificationChannel.Sms);
        var whatsapp = new ScriptedSender(NotificationChannel.Whatsapp);
        var booking = await Done();
        await using var worker = new TestWorker(_shared, _name, sms, whatsapp: whatsapp);
        var email = worker.Services.GetServices<INotificationSender>().OfType<ScriptedSender>().Single(sender => sender.Channel == NotificationChannel.Email);
        (whatsapp.Answer, email.Answer) = (Fail, Fail);
        await using var scope = worker.NewScope();
        var deliver = scope.ServiceProvider.GetRequiredService<DeliverEvent>();
        var ids = new Dictionary<string, string> { ["bookingId"] = booking.Id.ToString() };

        Assert.Equal(DeliveryOutcome.Retry, await deliver.RunAsync(new DeliverEventCommand("event-1", "REVIEW_REQUEST", ids, 0), Cancel));
        using var review = await Submit(booking, 5);
        Assert.Equal(DeliveryOutcome.Done, await deliver.RunAsync(new DeliverEventCommand("event-1", "REVIEW_REQUEST", ids, 1), Cancel));

        Assert.Single(whatsapp.Messages);
        Assert.Single(email.Messages);
        Assert.Empty(sms.Messages);
        Assert.Equal(
            [("EMAIL", "SKIPPED"), ("WHATSAPP", "FAILED")],
            (await worker.All("notifications")).Select(record => (record["channel"].AsString, record["status"].AsString)).Order());

        static Task<SendResult> Fail() => Task.FromResult(SendResult.Failed("PROVIDER_UNAVAILABLE"));
    }

    [Fact]
    public async Task ReviewLink_IsNotSentWhenItMakesNoSense()
    {
        var closed = _patient with { PatientId = EntityId.New() };
        await BookingData.SavePatient(_database, closed.PatientId, PatientStatus.Closed);
        var reviewed = await Done();
        using var review = await Submit(reviewed, 5);
        var notDone = await Save(BookingStatus.InProgress);
        var ofClosed = await Done(patient: closed);

        await using var worker = await Worker();
        foreach (var booking in new[] { reviewed, notDone, ofClosed })
        {
            await worker.Confirm(booking.Id.ToString(), "REVIEW_REQUEST");
        }

        await Eventually.IsTrue(async () => (await worker.All("notifications")).Count == 5);

        var skipped = (await worker.All("notifications")).Where(record => record["recipientType"] == "PATIENT").ToList();
        Assert.Equal(
            ["ALREADY_REVIEWED", "BOOKING_CHANGED", "PERSON_ERASED"],
            skipped.Select(record => record["skipReason"].AsString).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(await worker.All("fakeMessages"), message => message["template"] == "review_request");
    }

    [Fact]
    public async Task ReviewPosted_TellsTheDoctorAndTheClinic_WithoutTheTextOrTheName()
    {
        await _database.GetCollection<StaffUserDocument>(StaffUserDocument.Collection).InsertOneAsync(
            new StaffUserDocument
            {
                Id = ObjectId.Parse(_patient.StaffUserId),
                Email = "doctor@example.com",
                PasswordHash = "set",
                Role = UserRole.Doctor,
                DoctorId = ObjectId.Parse(_patient.DoctorId),
                Permissions = [],
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            },
            cancellationToken: Cancel);
        using var review = await Submit(await Done(), 1, "My fever is gone");

        await using var worker = await Worker();
        await Eventually.IsTrue(async () => (await worker.All("fakeMessages")).Count == 2);

        var messages = await worker.All("fakeMessages");
        Assert.Equal(
            new[] { $"{_patient.ClinicId}@example.com", "doctor@example.com" }.Order(StringComparer.Ordinal),
            messages.Select(message => message["to"].AsString).Order(StringComparer.Ordinal));
        Assert.All(messages, message =>
        {
            Assert.Equal(("EMAIL", "review_posted"), (message["channel"].AsString, message["template"].AsString));
            Assert.DoesNotContain("fever", message.ToJson(), StringComparison.Ordinal);
            Assert.DoesNotContain("Meena", message.ToJson(), StringComparison.Ordinal);
        });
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

    private static async Task<JsonElement> Read(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private async Task<TestWorker> Worker()
    {
        var worker = new TestWorker(_shared, _name);
        await worker.StartAsync();
        return worker;
    }

    private Task<BookingDocument> Save(BookingStatus status, TenantOwner? patient = null) =>
        BookingData.SaveBooking(_database, patient ?? _patient, DateTime.UtcNow, status);

    private async Task<BookingDocument> Done(DateTime? at = null, TenantOwner? patient = null)
    {
        var booking = await Save(BookingStatus.Done, patient);
        if (at is { } done)
        {
            await _database.GetCollection<BookingDocument>(BookingDocument.Collection).UpdateOneAsync(
                stored => stored.Id == booking.Id,
                Builders<BookingDocument>.Update.Set(stored => stored.StatusHistory, [new StatusChange(BookingStatus.Done, done)]),
                cancellationToken: Cancel);
        }

        return booking;
    }

    private Task<HttpResponseMessage> Submit(BookingDocument booking, int rating, string? text = null, TenantOwner? patient = null) =>
        Send(HttpMethod.Post, $"bookings/{booking.Id}/review", new { rating, text }, patient);

    private async Task Withdraw(string purpose, TenantOwner? patient = null)
    {
        using var response = await Send(
            HttpMethod.Put, $"me/consents/{purpose}", new { granted = false, noticeVersion = ConsentNotices.CurrentVersion }, patient);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body = null, TenantOwner? patient = null) =>
        SendAs(patient ?? _patient, new HttpRequestMessage(method, $"/api/v1/{path}") { Content = body is null ? null : JsonContent.Create(body) });

    private async Task<HttpResponseMessage> SendAs(TenantOwner caller, HttpRequestMessage request)
    {
        var scope = caller.Role == UserRole.Doctor ? StaffScope.OfDoctor(caller.DoctorId) : null;
        var token = _api.Services.GetRequiredService<IAccessTokens>().Issue(caller.UserId, caller.Role, scope).Token;
        request.Headers.Authorization = new("Bearer", token);
        return await _client.SendAsync(request, Cancel);
    }

    private async Task AssertTotals(int sum, int count, double score)
    {
        var doctor = (await All("doctors")).Single(stored => stored["_id"].ToString() == _patient.DoctorId);
        Assert.Equal((sum, count), (doctor["ratingSum"].AsInt32, doctor["ratingCount"].AsInt32));
        Assert.Equal(score, doctor["rankScore"].AsDouble, 10);
    }

    private async Task AssertNothingSaved()
    {
        Assert.Empty(await All("reviews"));
        Assert.Empty(await All("outbox"));
        await AssertTotals(0, 0, 0);
    }

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(new BsonDocument()).ToListAsync(Cancel);
}
