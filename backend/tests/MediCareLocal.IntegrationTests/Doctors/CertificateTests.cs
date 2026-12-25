using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Doctors;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.IntegrationTests.Auth;
using MediCareLocal.IntegrationTests.Notifications;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Doctors;

/// <summary>QA-DOC-03: the certificate of a doctor, and what an admin decides, through HTTP and with the real database.</summary>
public sealed class CertificateTests : IAsyncLifetime
{
    private const string Reason = "The number does not match";
    private const int LargestFile = 5 * 1024 * 1024;

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, .. "the certificate of Dr Asha Sen"u8];
    private static readonly byte[] Pdf = [.. "%PDF-1.7 another certificate"u8];
    private static readonly byte[] Program = [.. "MZ this is a program"u8];

    private readonly ApiFactory _api;
    private readonly TestWorker _worker;
    private readonly MongoClient _mongo;
    private readonly IMongoDatabase _database;
    private readonly string _folder;
    private readonly string _adminId = EntityId.New();
    private HttpClient _client = null!;
    private Clinic _clinic = null!;

    public CertificateTests(SharedDependencies shared)
    {
        var name = TestWorker.NewName();
        var settings = shared.Settings;
        _folder = Path.Combine(settings["Certificates:Path"]!, name);
        _worker = new TestWorker(shared, name, certificates: _folder);
        settings["Mongo:Database"] = name;
        settings["Certificates:Path"] = _folder;
        settings["RateLimits:invitation:Requests"] = "1000";
        _api = new ApiFactory(settings);
        _mongo = new MongoClient(settings["Mongo:ConnectionString"]);
        _database = _mongo.GetDatabase(name);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private string Admin => Token(UserRole.Admin, _adminId, StaffScope.OfAdmin([AdminPermissions.Approve]));

    private string[] Files => Directory.Exists(_folder) ? Directory.GetFiles(_folder) : [];

    public async ValueTask InitializeAsync()
    {
        _client = _api.CreateClient();
        _clinic = await SaveClinic("clinic@example.com");
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _api.DisposeAsync();
        await _worker.DisposeAsync();
        _mongo.Dispose();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task Upload_StoresAnEncryptedFileUnderARandomName()
    {
        var doctor = await AddDoctor();

        await Uploaded(doctor, Jpeg, "asha-sen.jpg");

        var record = Assert.Single(await All("verificationDocuments"));
        var file = Assert.Single(Files);
        Assert.Equal(doctor.Id, record["doctorId"].ToString());
        Assert.Equal("image/jpeg", record["contentType"].AsString);
        Assert.Equal(record["storageKey"].AsString, Path.GetFileName(file));
        Assert.Matches("^[0-9a-f]{32}$", record["storageKey"].AsString);
        var stored = await File.ReadAllBytesAsync(file, Cancel);
        Assert.DoesNotContain("Asha", Encoding.Latin1.GetString(stored), StringComparison.Ordinal);
        Assert.False(stored.AsSpan().StartsWith(Jpeg.AsSpan(0, 3)));
        Assert.DoesNotContain("asha-sen", record.ToString(), StringComparison.Ordinal);
        Assert.Single(await Audits("CERTIFICATE_UPLOADED"), audit => audit["entityId"].ToString() == doctor.Id);
    }

    [Fact]
    public async Task Upload_OfAProgramRenamedToPng_IsRefusedAndLeavesNothing()
    {
        var doctor = await AddDoctor();

        using var response = await Upload(_clinic.Token, doctor.Id, Program, "certificate.png", "image/png");

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "FILE_NOT_ACCEPTED");
        Assert.Empty(Files);
        Assert.Empty(await All("verificationDocuments"));
    }

    [Theory]
    [InlineData(LargestFile, true)]
    [InlineData(LargestFile + 1, false)]
    [InlineData(0, false)]
    public async Task Upload_AcceptsUpTo5Megabytes(int length, bool isFine)
    {
        var doctor = await AddDoctor();
        var content = new byte[length];
        Jpeg.AsSpan(0, Math.Min(3, length)).CopyTo(content);

        using var response = await Upload(_clinic.Token, doctor.Id, content);

        if (isFine)
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(content, await Bytes(await View(doctor)));
        }
        else
        {
            await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "FILE_NOT_ACCEPTED");
            Assert.Empty(Files);
        }
    }

    [Fact]
    public async Task Upload_FarTooLargeOrWithoutAFile_IsRefused()
    {
        var doctor = await AddDoctor();
        var content = new byte[7 * 1024 * 1024];
        Jpeg.CopyTo(content, 0);

        using var large = await Upload(_clinic.Token, doctor.Id, content);
        using var none = await Send(
            HttpMethod.Put, $"/clinic/doctors/{doctor.Id}/certificate", _clinic.Token, new MultipartFormDataContent { { new StringContent("a"), "other" } });

        Assert.Equal(HttpStatusCode.BadRequest, large.StatusCode);
        Assert.Contains(none.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity });
        Assert.Empty(Files);
    }

    [Fact]
    public async Task Upload_Again_ReplacesTheFirstFile()
    {
        var doctor = await AddDoctor();
        await Uploaded(doctor, Jpeg);

        await Uploaded(doctor, Pdf);

        Assert.Equal("application/pdf", Assert.Single(await All("verificationDocuments"))["contentType"].AsString);
        Assert.Single(Files);
        Assert.Equal(Pdf, await Bytes(await View(doctor)));
    }

    [Fact]
    public async Task Upload_ManyAtOnce_KeepsOneFileThatCanBeOpened()
    {
        var doctor = await AddDoctor();

        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Upload(_clinic.Token, doctor.Id, Jpeg)));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode));
        Assert.Single(await All("verificationDocuments"));
        Assert.Single(Files);
        Assert.Equal(Jpeg, await Bytes(await View(doctor)));
    }

    [Fact]
    public async Task Upload_ByAClinicWithoutAnActiveLink_FindsNoDoctor()
    {
        var doctor = await AddDoctor();
        var stranger = await SaveClinic("stranger@example.com");
        using var asked = await Send(HttpMethod.Post, "/clinic/doctors", stranger.Token, JsonContent.Create(Input("other@example.com")));
        Assert.Equal(HttpStatusCode.Accepted, asked.StatusCode);

        using var response = await Upload(stranger.Token, doctor.Id, Jpeg);

        await ApiErrorTests.ReadError(response, HttpStatusCode.NotFound, "NOT_FOUND");
        Assert.Empty(Files);
    }

    [Fact]
    public async Task Upload_ByASuspendedClinic_KeepsTheOldFile()
    {
        var doctor = await AddDoctor();
        await Uploaded(doctor, Jpeg);
        await Set("clinics", _clinic.Id, "status", "SUSPENDED");

        using var response = await Upload(_clinic.Token, doctor.Id, Pdf);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Equal(Jpeg, await Bytes(await View(doctor)));
    }

    [Theory]
    [InlineData("VERIFIED")]
    [InlineData("SUSPENDED")]
    [InlineData("CLOSED")]
    public async Task Upload_WhenNoAdminWillLookAtIt_IsRefused(string status)
    {
        var doctor = await AddDoctor();
        await Set("doctors", doctor.Id, "verificationStatus", status);

        using var response = await Upload(_clinic.Token, doctor.Id, Jpeg);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        Assert.Empty(Files);
    }

    [Fact]
    public async Task View_ByAnyoneButAnAdminWhoApproves_IsRefusedAndNotRecordedAsAView()
    {
        var doctor = await AddDoctor();
        await Uploaded(doctor, Jpeg);

        using var nobody = await Send(HttpMethod.Get, $"/admin/doctors/{doctor.Id}/certificate", token: null);
        await ApiErrorTests.ReadError(nobody, HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        foreach (var token in new[]
        {
            _clinic.Token,
            doctor.Token,
            Token(UserRole.FrontDesk, EntityId.New(), StaffScope.OfClinic(_clinic.Id)),
            Token(UserRole.Admin, EntityId.New(), StaffScope.OfAdmin([AdminPermissions.Settings, AdminPermissions.Audit])),
        })
        {
            foreach (var path in new[] { "/certificate", "" })
            {
                using var refused = await Send(HttpMethod.Get, $"/admin/doctors/{doctor.Id}{path}", token);
                await ApiErrorTests.ReadError(refused, HttpStatusCode.Forbidden, "FORBIDDEN");
            }

            using var decision = await Send(HttpMethod.Post, $"/admin/doctors/{doctor.Id}/decision", token, JsonContent.Create(new { action = "REJECT", reason = Reason }));
            await ApiErrorTests.ReadError(decision, HttpStatusCode.Forbidden, "FORBIDDEN");
        }

        Assert.Empty(await Audits("CERTIFICATE_VIEWED"));
    }

    [Fact]
    public async Task View_ByAnAdmin_GivesADownloadAndWritesAnAuditRecordEachTime()
    {
        var doctor = await AddDoctor();
        await Uploaded(doctor, Jpeg);

        using var first = await View(doctor);
        using var second = await View(doctor);

        Assert.Equal(Jpeg, await first.Content.ReadAsByteArrayAsync(Cancel));
        Assert.Equal("application/octet-stream", first.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", first.Content.Headers.ContentDisposition!.DispositionType);
        Assert.True(first.Headers.CacheControl!.NoStore);
        var audits = await Audits("CERTIFICATE_VIEWED");
        Assert.Equal(2, audits.Count);
        Assert.All(audits, audit => Assert.Equal((_adminId, doctor.Id), (audit["actorId"].ToString(), audit["entityId"].ToString())));
    }

    [Theory]
    [InlineData("65f0c0ffee65f0c0ffee65ff")]
    [InlineData("nonsense")]
    [InlineData(null)]
    public async Task View_WithoutACertificateOrADoctor_Is404(string? id)
    {
        var doctor = await AddDoctor();

        using var response = await Send(HttpMethod.Get, $"/admin/doctors/{id ?? doctor.Id}/certificate", Admin);

        await ApiErrorTests.ReadError(response, HttpStatusCode.NotFound, "NOT_FOUND");
        Assert.Empty(await Audits("CERTIFICATE_VIEWED"));
    }

    [Fact]
    public async Task Review_ShowsOtherDoctorsWithTheSameNumber()
    {
        var doctor = await AddDoctor();
        var twin = await AddDoctor("twin@example.com", council: "West Bengal Medical Council", number: "WB-12345");
        await AddDoctor("other@example.com", number: "999");
        await Uploaded(doctor, Pdf);

        var review = await Review(doctor);

        Assert.Equal(twin.Id, Assert.Single(review.GetProperty("sameNumber").EnumerateArray()).GetProperty("id").GetString());
        Assert.Equal("application/pdf", review.GetProperty("certificate").GetProperty("contentType").GetString());
        Assert.False(review.GetProperty("hasAccepted").GetBoolean());
        Assert.Equal("Dr Asha Sen", review.GetProperty("doctor").GetProperty("name").GetString());
        using var unknown = await Send(HttpMethod.Get, "/admin/doctors/nonsense", Admin);
        await ApiErrorTests.ReadError(unknown, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Approve_VerifiesTheDoctorAndSavesWhoAndWhen()
    {
        var doctor = await Ready();

        var answer = await Read(await Approve(doctor));

        Assert.Equal("VERIFIED", answer.GetProperty("verificationStatus").GetString());
        var stored = await Stored(doctor);
        Assert.Equal("VERIFIED", stored["verificationStatus"].AsString);
        Assert.Equal("APPROVE", stored["decision"].AsString);
        Assert.Equal(_adminId, stored["decidedBy"].ToString());
        Assert.Equal(_adminId, Assert.Single(await Audits("DOCTOR_VERIFIED"))["actorId"].ToString());
        var certificate = Assert.Single(await All("verificationDocuments"));
        Assert.Equal(TimeSpan.FromDays(30), certificate["deleteAfter"].ToUniversalTime() - stored["decidedAt"].ToUniversalTime());
    }

    [Fact]
    public async Task Approve_BeforeTheDoctorGaveTheConsent_IsRefused()
    {
        var doctor = await AddDoctor();
        await Uploaded(doctor, Jpeg);

        using (var unopened = await Approve(doctor))
        {
            await ApiErrorTests.ReadError(unopened, HttpStatusCode.Conflict, "DOCTOR_NOT_CONFIRMED");
        }

        await Set("staffUsers", doctor.UserId, "passwordHash", "a hash");
        using (var withoutConsent = await Approve(doctor))
        {
            await ApiErrorTests.ReadError(withoutConsent, HttpStatusCode.Conflict, "DOCTOR_NOT_CONFIRMED");
        }

        Assert.Equal("PENDING", (await Stored(doctor))["verificationStatus"].AsString);
        await Read(await Consent(doctor, granted: true));
        Assert.True((await Review(doctor)).GetProperty("hasAccepted").GetBoolean());
        await Read(await Approve(doctor));
    }

    [Fact]
    public async Task Approve_WithoutACertificate_IsRefused()
    {
        var doctor = await Ready(withCertificate: false);

        using var response = await Approve(doctor);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "CERTIFICATE_MISSING");
        Assert.Equal("PENDING", (await Stored(doctor))["verificationStatus"].AsString);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Approve_WhenTheDetailsChangedAfterTheAdminLooked_IsRefused(bool changesNumber)
    {
        var doctor = await Ready();
        var version = (await Review(doctor)).GetProperty("reviewVersion").GetString();
        if (changesNumber)
        {
            await Read(await Correct(doctor, "777"));
        }
        else
        {
            await Uploaded(doctor, Pdf);
        }

        using var response = await Decide(doctor, "APPROVE", version: version);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        await Read(await Approve(doctor));
    }

    [Fact]
    public async Task Approve_WithoutTheReviewVersion_NamesTheField()
    {
        var doctor = await Ready();

        using var response = await Decide(doctor, "APPROVE");

        var error = await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.True(error.GetProperty("fields").TryGetProperty("reviewVersion", out _));
    }

    [Theory]
    [InlineData("REJECT", null)]
    [InlineData("REJECT", " ")]
    [InlineData("SUSPEND", null)]
    public async Task RejectOrSuspend_WithoutAReason_IsRefused(string action, string? reason)
    {
        var doctor = await Ready();

        using var response = await Decide(doctor, action, reason);

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "REASON_REQUIRED");
    }

    [Fact]
    public async Task Decide_WithoutAnAction_ChangesNothing()
    {
        var doctor = await Ready();

        using var response = await Send(HttpMethod.Post, $"/admin/doctors/{doctor.Id}/decision", Admin, JsonContent.Create(new { }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("PENDING", (await Stored(doctor))["verificationStatus"].AsString);
    }

    [Fact]
    public async Task Reject_IsAnsweredByANewCertificate()
    {
        var doctor = await Ready();

        var rejected = await Read(await Decide(doctor, "REJECT", $" {Reason} "));

        Assert.Equal(("REJECTED", Reason), (rejected.GetProperty("verificationStatus").GetString(), rejected.GetProperty("verificationReason").GetString()));
        Assert.False(Assert.Single(await All("verificationDocuments"))["deleteAfter"].IsBsonNull);
        using (var wrong = await Approve(doctor))
        {
            await ApiErrorTests.ReadError(wrong, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        }

        await Uploaded(doctor, Pdf);
        var stored = await Stored(doctor);
        Assert.Equal("PENDING", stored["verificationStatus"].AsString);
        Assert.True(!stored.TryGetValue("verificationReason", out var reason) || reason.IsBsonNull);
        Assert.True(!Assert.Single(await All("verificationDocuments")).TryGetValue("deleteAfter", out var at) || at.IsBsonNull);
        await Read(await Approve(doctor));
    }

    [Fact]
    public async Task SuspendAndRestore_FollowTheWorkflowAndLeaveTheCertificateAlone()
    {
        var doctor = await Ready();
        await Read(await Approve(doctor));
        var deleteAfter = Assert.Single(await All("verificationDocuments"))["deleteAfter"];

        Assert.Equal("SUSPENDED", (await Read(await Decide(doctor, "SUSPEND", Reason))).GetProperty("verificationStatus").GetString());
        using (var correction = await Correct(doctor, "777"))
        {
            await ApiErrorTests.ReadError(correction, HttpStatusCode.Conflict, "INVALID_STATE_CHANGE");
        }

        Assert.Equal("VERIFIED", (await Read(await Decide(doctor, "RESTORE"))).GetProperty("verificationStatus").GetString());
        Assert.Equal(deleteAfter, Assert.Single(await All("verificationDocuments"))["deleteAfter"]);
    }

    [Fact]
    public async Task ApproveAndReject_AtTheSameTime_OnlyOneCounts()
    {
        var doctor = await Ready();
        var version = (await Review(doctor)).GetProperty("reviewVersion").GetString();

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Decide(doctor, i % 2 == 0 ? "APPROVE" : "REJECT", Reason, version)));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
        Assert.Equal(7, answers.Count(answer => answer.StatusCode == HttpStatusCode.Conflict));
        Assert.Single(await All("outbox"), record => record["type"] == "DOCTOR_DECIDED");
    }

    [Fact]
    public async Task Correct_TheRegistrationNumber_ReturnsTheDoctorToPending()
    {
        var doctor = await Ready();
        await Read(await Approve(doctor));

        var same = await Read(await Correct(doctor, "wb 12345"));
        Assert.Equal("VERIFIED", same.GetProperty("verificationStatus").GetString());
        var answer = await Read(await Correct(doctor, "WB 777"));

        Assert.Equal("PENDING", answer.GetProperty("verificationStatus").GetString());
        var stored = await Stored(doctor);
        Assert.Equal(("WB 777", "WBMC:WB777", "WB777"), (
            stored["registrationNumber"].AsString, stored["registrationKey"].AsString, stored["registrationNumberKey"].AsString));
        Assert.Equal(
            ["registrationNumber", "verificationStatus"],
            Assert.Single(await Audits("DOCTOR_CORRECTED"))["changedFields"].AsBsonArray.Select(field => field.AsString));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Correct_WithoutARegistrationNumber_IsRefused(string? number)
    {
        var doctor = await AddDoctor();

        using var response = await Correct(doctor, number);

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "REGISTRATION_NUMBER_REQUIRED");
    }

    [Fact]
    public async Task Correct_ToTheRegistrationOfAnotherDoctor_IsRefused()
    {
        await AddDoctor("other@example.com", number: "777");
        var doctor = await AddDoctor();

        using var response = await Correct(doctor, "777");

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "IN_USE");
        Assert.Equal("wb 12345", (await Stored(doctor))["registrationNumber"].AsString);
    }

    [Fact]
    public async Task Certificate_IsGone30DaysAfterTheDecision()
    {
        var doctor = await Ready();
        var waiting = await AddDoctor("waiting@example.com", number: "999");
        await Uploaded(waiting, Jpeg);
        await Read(await Approve(doctor));

        await Clean(TimeSpan.FromDays(30) - TimeSpan.FromMinutes(5));
        Assert.Equal(2, Files.Length);

        await Clean(TimeSpan.FromDays(30));

        Assert.Equal(waiting.Id, Assert.Single(await All("verificationDocuments"))["doctorId"].ToString());
        Assert.Single(Files);
        using var view = await View(doctor);
        await ApiErrorTests.ReadError(view, HttpStatusCode.NotFound, "NOT_FOUND");
        Assert.Equal(doctor.Id, Assert.Single(await Audits("CERTIFICATE_DELETED"))["entityId"].ToString());
        Assert.Equal("VERIFIED", (await Stored(doctor))["verificationStatus"].AsString);
    }

    [Fact]
    public async Task Worker_DeletesByItselfWhatIsDue()
    {
        var doctor = await Ready();
        await Read(await Consent(doctor, granted: false));

        // The withdrawal closes the certificate at once, also before the worker comes.
        using (var view = await View(doctor))
        {
            await ApiErrorTests.ReadError(view, HttpStatusCode.NotFound, "NOT_FOUND");
        }

        await _worker.StartAsync();

        await Eventually.IsTrue(async () => Files.Length == 0 && (await All("verificationDocuments")).Count == 0);
    }

    [Fact]
    public async Task Certificate_ThatEndedWithTheConsent_IsNotBroughtBackByARejection()
    {
        var doctor = await Ready();
        await Read(await Consent(doctor, granted: false));
        await Read(await Consent(doctor, granted: true));

        await Read(await Decide(doctor, "REJECT", Reason));

        using var view = await View(doctor);
        await ApiErrorTests.ReadError(view, HttpStatusCode.NotFound, "NOT_FOUND");
        await Clean(TimeSpan.FromMinutes(1));
        Assert.Empty(Files);
    }

    [Fact]
    public async Task Certificate_IsGoneAfter30Days_AlsoWhenTheDoctorIsPendingAgain()
    {
        var doctor = await Ready();
        await Read(await Decide(doctor, "REJECT", Reason));
        await Read(await Correct(doctor, "777"));

        await Clean(TimeSpan.FromDays(30));

        Assert.Empty(Files);
        using var response = await Approve(doctor);
        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "CERTIFICATE_MISSING");
    }

    [Fact]
    public async Task Approve_WhileAnotherCertificateComesIn_NeverApprovesTheUnseenOne()
    {
        for (var i = 0; i < 6; i++)
        {
            var doctor = await Ready(email: $"race{i}@example.com", number: $"88{i}");
            var version = (await Review(doctor)).GetProperty("reviewVersion").GetString();

            var answers = await Task.WhenAll(Decide(doctor, "APPROVE", version: version), Upload(_clinic.Token, doctor.Id, Pdf));

            Assert.Single(answers, answer => answer.IsSuccessStatusCode);
            var certificate = Assert.Single(await All("verificationDocuments"), stored => stored["doctorId"].ToString() == doctor.Id);
            var isApproved = answers[0].IsSuccessStatusCode;
            Assert.Equal(isApproved ? "VERIFIED" : "PENDING", (await Stored(doctor))["verificationStatus"].AsString);
            Assert.Equal(isApproved ? "image/jpeg" : "application/pdf", certificate["contentType"].AsString);
        }
    }

    [Fact]
    public async Task Approve_WhileTheConsentIsWithdrawn_NeverLeavesAVerifiedDoctor()
    {
        for (var i = 0; i < 6; i++)
        {
            var doctor = await Ready(email: $"race{i}@example.com", number: $"88{i}");
            var version = (await Review(doctor)).GetProperty("reviewVersion").GetString();

            await Task.WhenAll(Decide(doctor, "APPROVE", version: version), Consent(doctor, granted: false));

            Assert.Equal("CLOSED", (await Stored(doctor))["verificationStatus"].AsString);
            using var view = await View(doctor);
            Assert.Equal(HttpStatusCode.NotFound, view.StatusCode);
        }
    }

    [Fact]
    public async Task Clean_RemovesFilesWithoutARecord_ButNoNewOnesAndNoOthers()
    {
        var doctor = await AddDoctor();
        await Uploaded(doctor, Jpeg);
        var lost = Path.Combine(_folder, new string('a', 32));
        var foreign = Path.Combine(_folder, "readme.txt");
        await File.WriteAllTextAsync(lost, "lost", Cancel);
        await File.WriteAllTextAsync(foreign, "keep", Cancel);

        await Clean(TimeSpan.FromMinutes(30));
        Assert.Equal(3, Files.Length);
        await Clean(TimeSpan.FromHours(2));

        Assert.False(File.Exists(lost));
        Assert.True(File.Exists(foreign));
        Assert.Equal(Jpeg, await Bytes(await View(doctor)));
    }

    [Theory]
    [InlineData("REJECT", "doctor_rejected", true)]
    [InlineData("APPROVE", "doctor_verified", false)]
    public async Task Decided_TellsTheDoctorAndTheClinic(string action, string template, bool hasReason)
    {
        var doctor = await Ready();
        await Read(action == "APPROVE" ? await Approve(doctor) : await Decide(doctor, action, Reason));

        await _worker.StartAsync();

        await Eventually.IsTrue(async () => (await Messages("doctor_")).Count == 2);
        var messages = await Messages("doctor_");
        Assert.Equal(["asha@example.com", "clinic@example.com"], messages.Select(message => message["to"].AsString).Order());
        Assert.All(messages, message =>
        {
            Assert.Equal(template, message["template"].AsString);
            Assert.Equal(hasReason, message["text"].AsString.Contains(Reason, StringComparison.Ordinal));
        });
    }

    [Fact]
    public async Task Decided_NeverWritesToAnEmailThatNobodyConfirmed_AndNotAboutAnOldDecision()
    {
        var unopened = await AddDoctor();
        await Read(await Decide(unopened, "REJECT", Reason));
        var corrected = await AddDoctor("roy@example.com", number: "999");
        await Set("staffUsers", corrected.UserId, "passwordHash", "a hash");
        await Read(await Decide(corrected, "REJECT", Reason));
        await Read(await Correct(corrected, "777"));

        await _worker.StartAsync();

        await Eventually.IsTrue(async () => (await All("notifications")).Count(sent => sent["status"] == "SKIPPED") == 3);
        Assert.Equal("clinic@example.com", Assert.Single(await Messages("doctor_"))["to"].AsString);
    }

    private static Dictionary<string, object?> Input(string email, string council = "WBMC", string number = "wb 12345") => new()
    {
        ["name"] = "Dr Asha Sen",
        ["email"] = email,
        ["qualification"] = "MBBS",
        ["experienceYears"] = 5,
        ["registrationNumber"] = number,
        ["registrationCouncil"] = council,
        ["categoryId"] = "65f0c0ffee65f0c0ffee65ca",
    };

    private static async Task<JsonElement> Read(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        }
    }

    private static async Task<byte[]> Bytes(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadAsByteArrayAsync(Cancel);
        }
    }

    /// <summary>The job of the worker, as it runs this much later.</summary>
    private async Task Clean(TimeSpan later)
    {
        await using var scope = _worker.NewScope();
        var services = scope.ServiceProvider;
        await new DeleteOldCertificatesHandler(
            services.GetRequiredService<IUnitOfWork>(),
            services.GetRequiredService<ICertificateRepository>(),
            services.GetRequiredService<ICertificateStore>(),
            new ShiftedTime { Shift = later }).HandleAsync(Cancel);
    }

    private async Task<Login> AddDoctor(string email = "asha@example.com", string council = "WBMC", string number = "wb 12345")
    {
        var input = Input(email, council, number);
        input["categoryId"] = (await All("categories")).First(category => category["active"].AsBoolean)["_id"].ToString();
        using var response = await Send(HttpMethod.Post, "/clinic/doctors", _clinic.Token, JsonContent.Create(input));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetString()!;
        var userId = Assert.Single(await All("staffUsers"), user => user["email"] == email)["_id"].ToString()!;
        return new Login(id, userId, Token(UserRole.Doctor, userId, StaffScope.OfDoctor(id)));
    }

    /// <summary>A doctor who opened the invitation and gave the consent, so that an admin can approve.</summary>
    private async Task<Login> Ready(bool withCertificate = true, string email = "asha@example.com", string number = "wb 12345")
    {
        var doctor = await AddDoctor(email, number: number);
        await Set("staffUsers", doctor.UserId, "passwordHash", "a hash");
        await Read(await Consent(doctor, granted: true));
        if (withCertificate)
        {
            await Uploaded(doctor, Jpeg);
        }

        return doctor;
    }

    private async Task Uploaded(Login doctor, byte[] content, string name = "scan")
    {
        using var response = await Upload(_clinic.Token, doctor.Id, content, name);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private Task<HttpResponseMessage> Upload(string token, string doctorId, byte[] content, string name = "scan", string type = "image/jpeg")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(type);
        return Send(HttpMethod.Put, $"/clinic/doctors/{doctorId}/certificate", token, new MultipartFormDataContent { { file, "file", name } });
    }

    private Task<HttpResponseMessage> View(Login doctor) => Send(HttpMethod.Get, $"/admin/doctors/{doctor.Id}/certificate", Admin);

    private async Task<JsonElement> Review(Login doctor) => await Read(await Send(HttpMethod.Get, $"/admin/doctors/{doctor.Id}", Admin));

    private async Task<HttpResponseMessage> Approve(Login doctor) =>
        await Decide(doctor, "APPROVE", version: (await Review(doctor)).GetProperty("reviewVersion").GetString());

    private Task<HttpResponseMessage> Decide(Login doctor, string action, string? reason = null, string? version = null) =>
        Send(HttpMethod.Post, $"/admin/doctors/{doctor.Id}/decision", Admin, JsonContent.Create(new { action, reason, reviewVersion = version }));

    private Task<HttpResponseMessage> Correct(Login doctor, string? number) => Send(
        HttpMethod.Put, "/doctor/registration", doctor.Token, JsonContent.Create(new { name = "Dr Asha Sen", registrationNumber = number, registrationCouncil = "WBMC" }));

    private Task<HttpResponseMessage> Consent(Login doctor, bool granted) => Send(
        HttpMethod.Put, "/me/consents/staff_account", doctor.Token, JsonContent.Create(new { granted, noticeVersion = ConsentNotices.CurrentVersion, locale = "en" }));

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, string? token, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, $"/api/v1{path}") { Content = content };
        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(request, Cancel);
    }

    private string Token(UserRole role, string userId, StaffScope scope) =>
        _api.Services.GetRequiredService<IAccessTokens>().Issue(userId, role, scope).Token;

    private async Task<Clinic> SaveClinic(string email)
    {
        var id = EntityId.New();
        await _database.GetCollection<BsonDocument>("clinics").InsertOneAsync(
            new BsonDocument
            {
                ["_id"] = ObjectId.Parse(id),
                ["name"] = "Sen Clinic",
                ["slug"] = id,
                ["email"] = email,
                ["phone"] = "+916000000001",
                ["address"] = new BsonDocument { ["line1"] = "1 Example Road", ["city"] = "Kolkata", ["district"] = "Kolkata", ["state"] = "West Bengal" },
                ["pinCode"] = "700091",
                ["location"] = new BsonDocument { ["type"] = "Point", ["coordinates"] = new BsonArray { 88.41, 22.58 } },
                ["serviceRadiusKm"] = 5.0,
                ["openingHours"] = new BsonArray(),
                ["languages"] = new BsonArray(),
                ["facilities"] = new BsonArray(),
                ["status"] = "ACTIVE",
                ["createdAt"] = DateTime.UtcNow,
                ["updatedAt"] = DateTime.UtcNow,
            },
            cancellationToken: Cancel);
        return new Clinic(id, Token(UserRole.ClinicAdmin, EntityId.New(), StaffScope.OfClinic(id)));
    }

    private Task Set(string collection, string id, string field, string value) => _database.GetCollection<BsonDocument>(collection)
        .UpdateOneAsync(new BsonDocument("_id", ObjectId.Parse(id)), Builders<BsonDocument>.Update.Set(field, value), cancellationToken: Cancel);

    private async Task<BsonDocument> Stored(Login doctor) => Assert.Single(await All("doctors"), stored => stored["_id"].ToString() == doctor.Id);

    private async Task<List<BsonDocument>> Audits(string action) => [.. (await All("auditLogs")).Where(audit => audit["action"] == action)];

    private async Task<List<BsonDocument>> Messages(string template) =>
        [.. (await All("fakeMessages")).Where(message => message["template"].AsString.StartsWith(template, StringComparison.Ordinal))];

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(Cancel);

    private sealed record Clinic(string Id, string Token);

    private sealed record Login(string Id, string UserId, string Token);
}
