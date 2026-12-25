using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure;
using MediCareLocal.Infrastructure.Schedules;
using MediCareLocal.IntegrationTests.Notifications;
using MediCareLocal.Worker;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Search;

/// <summary>
/// QA-SEARCH-02 and QA-SEARCH-03: the filters of the search, the pages of a clinic and a doctor, the free times
/// and the ranking. Through HTTP and with the real database, and with a clock that the test moves.
/// </summary>
public sealed class PublicListingTests : IAsyncLifetime
{
    private const string Pin = SearchData.Pin;

    private readonly MovableTime _time = new();
    private readonly ApiFactory _factory;
    private readonly ServiceProvider _worker;
    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> _api = null!;
    private HttpClient _client = null!;
    private IMongoDatabase _database = null!;
    private SearchData _data = null!;

    public PublicListingTests(SharedDependencies shared)
    {
        var settings = shared.Settings;
        settings["Mongo:Database"] = $"test-{Guid.NewGuid():N}";
        _factory = new ApiFactory(settings);
        _worker = new ServiceCollection()
            .AddLogging(logging => logging.ClearProviders())
            .AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .AddWorkerUseCases()
            .AddScoped<ICaller, TestDatabase.TestCaller>()
            .BuildServiceProvider(validateScopes: true);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    // 15:30 in India on 24 December 2026.
    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    public async ValueTask InitializeAsync()
    {
        _api = _factory.WithWebHostBuilder(host =>
            host.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_time)));
        _client = _api.CreateClient();
        _database = _api.Services.GetRequiredService<IMongoDatabase>();
        _data = new SearchData(_database);
        await _data.SaveArea(Pin, "Lake Town", km: 0);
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
    public async Task Filters_Combined_NeedOneDoctorWhoMatchesAllOfThem()
    {
        var dentist = await _data.SaveCategory("Dentist", sortOrder: 1);
        var childDoctor = await _data.SaveCategory("Child doctor", sortOrder: 2);
        await Clinic("Fits", km: 4, (dentist, 300, 45, Now.AddHours(1)));
        await Clinic("Too Expensive", km: 1, (dentist, 301, 45, Now.AddHours(1)));
        await Clinic("Badly Rated", km: 1, (dentist, 300, 44, Now.AddHours(1)));
        await Clinic("Busy Today", km: 1, (dentist, 300, 45, Now.AddDays(1)));
        await Clinic("Other Specialty", km: 1, (childDoctor, 300, 45, Now.AddHours(1)));
        await Clinic(
            "Only Together", km: 1, (dentist, 900, 50, Now.AddHours(1)), (childDoctor, 100, 50, Now.AddHours(1)), (dentist, 100, 10, null));

        var answer = await Search($"categoryId={dentist}&available=today&maxFee=300&minRating=4.5");

        Assert.Equal(["Fits"], Names(answer));
    }

    [Fact]
    public async Task Filter_ByCategory_IncludesItsSubcategories_ButNothingHidden()
    {
        var parent = await _data.SaveCategory("Dentist", sortOrder: 1);
        var child = await _data.SaveCategory("Braces", sortOrder: 1, parentId: parent);
        var hidden = await _data.SaveCategory("Hidden", sortOrder: 2, active: false);
        await Clinic("Parent", km: 1, (parent, null, 0, null));
        await Clinic("Child", km: 2, (child, null, 0, null));
        await Clinic("Hidden", km: 3, (hidden, null, 0, null));

        Assert.Equal(["Parent", "Child"], Names(await Search($"categoryId={parent}")));
        Assert.Equal(["Child"], Names(await Search($"categoryId={child}")));
        Assert.Empty(Names(await Search($"categoryId={hidden}")));
        Assert.Empty(Names(await Search($"categoryId={ObjectId.GenerateNewId()}")));
    }

    [Fact]
    public async Task Filter_ByFeeOrRating_LeavesOutDoctorsWithoutOne_AndComparesTheRatingThatPeopleSee()
    {
        var category = await _data.SaveCategory("Dentist", sortOrder: 1);
        await Clinic("Unknown", km: 1, (category, null, 0, null));
        var free = await _data.SaveClinic("Free Of Charge", km: 2);
        await _data.SaveDoctor(free, category, fee: 0, ratingSum: 447, ratingCount: 100);

        Assert.Equal(["Free Of Charge"], Names(await Search("maxFee=0")));

        // 4.47 is shown as 4.5.
        Assert.Equal(["Free Of Charge"], Names(await Search("minRating=4.5")));
        Assert.Empty(Names(await Search("minRating=4.6")));
        Assert.Equal(["Unknown", "Free Of Charge"], Names(await Search("")));
    }

    [Fact]
    public async Task AvailableToday_UsesTheIndiaDate_NearMidnight()
    {
        var category = await _data.SaveCategory("Dentist", sortOrder: 1);
        var midnight = new DateTime(2026, 12, 24, 18, 30, 0, DateTimeKind.Utc);
        await Clinic("Before Midnight", km: 1, (category, null, 0, midnight.AddMinutes(-5)));
        await Clinic("After Midnight", km: 2, (category, null, 0, midnight.AddMinutes(5)));

        // 23:50 in India.
        _time.Pass(midnight.AddMinutes(-10) - Now);
        Assert.Equal(["Before Midnight"], Names(await Search("available=today")));

        // 00:01 in India, and still 24 December in UTC.
        _time.Pass(TimeSpan.FromMinutes(11));
        Assert.Equal(["After Midnight"], Names(await Search("available=today")));
    }

    [Fact]
    public async Task AvailableThisWeek_IsTodayAndTheSixDaysAfterIt()
    {
        var category = await _data.SaveCategory("Dentist", sortOrder: 1);
        var endOfWeek = new DateTime(2026, 12, 30, 18, 30, 0, DateTimeKind.Utc);
        await Clinic("Seventh Day", km: 1, (category, null, 0, endOfWeek.AddMinutes(-10)));
        await Clinic("Eighth Day", km: 2, (category, null, 0, endOfWeek));

        Assert.Equal(["Seventh Day"], Names(await Search("available=week")));
        Assert.Equal(["Seventh Day", "Eighth Day"], Names(await Search("")));
    }

    [Fact]
    public async Task NextFree_IsTheEarliestTimeThatCanBeBooked_AtThatClinic()
    {
        var category = await _data.SaveCategory("Dentist", sortOrder: 1);
        var first = await _data.SaveClinic("First", km: 1);
        var second = await _data.SaveClinic("Second", km: 2);
        await _data.SaveClinic("Nobody", km: 3);
        var doctor = await _data.SaveDoctor(first, category);
        await _data.SaveLink(second, doctor);
        await _data.SaveSlot(first, doctor, Now.AddMinutes(-20));
        await _data.SaveSlot(first, doctor, Now);
        await _data.SaveSlot(first, doctor, Now.AddMinutes(10), SlotStatus.Booked);
        await _data.SaveSlot(first, doctor, Now.AddMinutes(20), SlotStatus.Blocked);
        await _data.SaveSlot(first, doctor, Now.AddMinutes(30), SlotStatus.Held, holdExpiresAt: Now.AddMinutes(5));
        await _data.SaveSlot(first, doctor, Now.AddMinutes(40), SlotStatus.Held, holdExpiresAt: Now.AddSeconds(-1));
        await _data.SaveSlot(first, doctor, Now.AddMinutes(50));
        await _data.SaveSlot(second, doctor, Now.AddMinutes(60));

        var items = Items(await Search(""));

        Assert.Equal(Now.AddMinutes(40), items[0].GetProperty("nextFreeAt").GetDateTime().ToUniversalTime());
        Assert.Equal(Now.AddMinutes(60), items[1].GetProperty("nextFreeAt").GetDateTime().ToUniversalTime());
        Assert.Equal(JsonValueKind.Null, items[2].GetProperty("nextFreeAt").ValueKind);
        var page = await Read($"public/doctors/dr-{doctor}");
        Assert.Equal(Now.AddMinutes(40), page.GetProperty("nextFreeAt").GetDateTime().ToUniversalTime());
        Assert.Equal(
            [("First", Now.AddMinutes(40)), ("Second", Now.AddMinutes(60))],
            page.GetProperty("clinics").EnumerateArray().Select(clinic => (
                clinic.GetProperty("name").GetString()!, clinic.GetProperty("nextFreeAt").GetDateTime().ToUniversalTime())));
    }

    [Fact]
    public async Task NextFree_WithFilters_IsOfTheDoctorsWhoMatch_AndTheRestOfTheCardIsNot()
    {
        var dentist = await _data.SaveCategory("Dentist", sortOrder: 1);
        var childDoctor = await _data.SaveCategory("Child doctor", sortOrder: 2);
        await Clinic("Both", km: 1, (dentist, 300, 0, Now.AddHours(3)), (childDoctor, 300, 0, Now.AddHours(1)));

        var card = Assert.Single(Items(await Search($"categoryId={dentist}")));

        Assert.Equal(Now.AddHours(3), card.GetProperty("nextFreeAt").GetDateTime().ToUniversalTime());
        Assert.Equal(2, card.GetProperty("doctorCount").GetInt32());
        Assert.Equal(2, card.GetProperty("specialties").GetArrayLength());
    }

    [Fact]
    public async Task Filters_InPages_ReturnEveryMatchOnce()
    {
        var category = await _data.SaveCategory("Dentist", sortOrder: 1);
        for (var i = 0; i < 5; i++)
        {
            await Clinic($"Match {i}", km: 1 + (i / 2), (category, 100, 0, null));
            await Clinic($"Other {i}", km: 1 + (i / 2), (category, 200, 0, null));
        }

        var found = await AllPages("maxFee=100&limit=2");

        Assert.Equal(["Match 0", "Match 1", "Match 2", "Match 3", "Match 4"], found.Names.Order(StringComparer.Ordinal));
    }

    /// <summary>One request looks at a limited number of clinics, so a rare match can be on a later page.</summary>
    [Fact]
    public async Task Filters_WithARareMatchBehindVeryManyClinics_FindItOnALaterPage()
    {
        await _data.SaveManyClinics(1001);
        await Clinic("Rare", km: 3, (await _data.SaveCategory("Dentist", sortOrder: 1), 100, 0, null));

        var first = await Search("maxFee=100");
        var found = await AllPages("maxFee=100");

        Assert.Empty(Items(first));
        Assert.NotNull(first.GetProperty("nextCursor").GetString());
        Assert.Empty(first.GetProperty("nearestAreas").EnumerateArray());
        Assert.Equal(["Rare"], found.Names);
        Assert.Equal(2, found.Pages);
    }

    [Fact]
    public async Task Filters_WithoutAMatch_OfferNearestAreasOnlyWhenThereIsNoClinicHere()
    {
        await _data.SaveArea("700200", "Hill Town", km: 100);
        await _data.SaveClinic("Far", km: 100, pinCode: "700200");
        Assert.Single((await Search("maxFee=100")).GetProperty("nearestAreas").EnumerateArray());

        await _data.SaveClinic("Here", km: 1);
        Assert.Empty((await Search("maxFee=100")).GetProperty("nearestAreas").EnumerateArray());
    }

    [Theory]
    [InlineData("categoryId=dentist", "categoryId")]
    [InlineData("available=tomorrow", "available")]
    [InlineData("available=0", "available")]
    [InlineData("maxFee=-1", "maxFee")]
    [InlineData("maxFee=cheap", "maxFee")]
    [InlineData("minRating=0.5", "minRating")]
    [InlineData("minRating=5.1", "minRating")]
    [InlineData("minRating=NaN", "minRating")]
    public async Task Filters_WithWrongInput_AreRefusedAndNameTheField(string query, string field)
    {
        using var response = await Get($"search/clinics?pinCode={Pin}&{query}");

        var error = await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.True(error.GetProperty("fields").TryGetProperty(field, out _), error.ToString());
    }

    /// <summary>QA-SEARCH-03. The other doctors give the platform an average of about 4.3.</summary>
    [Fact]
    public async Task Ranking_PutsFortyGoodRatingsBeforeOnePerfectOne()
    {
        var category = await _data.SaveCategory("Dentist", sortOrder: 1);
        var clinic = await _data.SaveClinic("First", km: 1);
        await _data.SaveDoctor(clinic, category, name: "Dr Bad", ratingSum: 20, ratingCount: 10);
        await _data.SaveDoctor(clinic, category, name: "Dr One Perfect", ratingSum: 5, ratingCount: 1);
        await _data.SaveDoctor(clinic, category, name: "Dr New");
        await _data.SaveDoctor(clinic, category, name: "Dr Forty Good", ratingSum: 192, ratingCount: 40);

        await RefreshRanking();

        var doctors = (await Read($"public/clinics/clinic-{clinic}")).GetProperty("doctors").EnumerateArray().ToList();
        Assert.Equal(
            ["Dr Forty Good", "Dr One Perfect", "Dr New", "Dr Bad"], doctors.Select(doctor => doctor.GetProperty("name").GetString()));
        Assert.Equal(4.8, doctors[0].GetProperty("ratingAverage").GetDouble());
        Assert.Equal(40, doctors[0].GetProperty("ratingCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, doctors[2].GetProperty("ratingAverage").ValueKind);

        // (5 x 217/51 + 192) / 45, and the average itself for a doctor without a rating.
        var stored = (await All("doctors")).ToDictionary(doctor => doctor["name"].AsString, doctor => doctor["rankScore"].ToDouble());
        Assert.Equal(((5 * 217 / 51.0) + 192) / 45, stored["Dr Forty Good"], 6);
        Assert.Equal(217 / 51.0, stored["Dr New"], 6);
    }

    [Fact]
    public async Task RefreshRanking_WritesOnlyWhatChanged_WithOneAuditRecord()
    {
        var clinic = await _data.SaveClinic("First", km: 1);
        var category = await _data.SaveCategory("Dentist", sortOrder: 1);
        await _data.SaveDoctor(clinic, category, ratingSum: 9, ratingCount: 2);
        await _data.SaveDoctor(clinic, category);

        Assert.Equal(2, await RefreshRanking());
        Assert.Equal(0, await RefreshRanking());

        Assert.Single(await All("auditLogs"), entry => entry["action"] == "RANKING_UPDATED");
    }

    [Fact]
    public async Task ClinicPage_ShowsTheClinicAndItsVisibleDoctorsOnly()
    {
        var category = await _data.SaveCategory("Dentist", sortOrder: 1);
        var hidden = await _data.SaveCategory("Hidden", sortOrder: 2, active: false);
        var clinic = await _data.SaveClinic("First", km: 1);
        var doctor = await _data.SaveDoctor(clinic, category, name: "Dr Visible");
        await _data.SaveDoctor(clinic, hidden, name: "Dr Without Category");
        await _data.SaveDoctor(await _data.SaveClinic("Second", km: 1), category, name: "Dr Elsewhere");
        foreach (var status in Enum.GetValues<VerificationStatus>().Where(status => status != VerificationStatus.Verified))
        {
            await _data.SaveDoctor(clinic, category, status);
        }

        foreach (var link in Enum.GetValues<AffiliationStatus>().Where(status => status != AffiliationStatus.Active))
        {
            await _data.SaveDoctor(clinic, category, link: link);
        }

        await _data.SaveSlot(clinic, doctor, Now.AddHours(1));

        var page = await Read($"public/clinics/clinic-{clinic}");

        Assert.Equal(["address", "doctors", "id", "location", "name", "openingHours", "phone", "slug"], Fields(page));
        Assert.Equal("09:30", page.GetProperty("openingHours")[0].GetProperty("opens").GetString());
        var doctors = page.GetProperty("doctors").EnumerateArray().OrderBy(card => card.GetProperty("name").GetString()).ToList();
        Assert.Equal(["Dr Visible", "Dr Without Category"], doctors.Select(card => card.GetProperty("name").GetString()));
        Assert.Equal(["category", "id", "name", "nextFreeAt", "ratingAverage", "ratingCount", "slug"], Fields(doctors[0]));
        Assert.Equal("Dentist", doctors[0].GetProperty("category").GetProperty("en").GetString());
        Assert.Equal(Now.AddHours(1), doctors[0].GetProperty("nextFreeAt").GetDateTime().ToUniversalTime());
        Assert.Equal(JsonValueKind.Null, doctors[1].GetProperty("category").ValueKind);
    }

    [Fact]
    public async Task DoctorPage_HasThePublicProfile_AndTheNumberOnlyWhenTheDoctorAllowsIt()
    {
        var category = await _data.SaveCategory("Dentist", sortOrder: 1);
        var clinic = await _data.SaveClinic("First", km: 1);
        var closed = await _data.SaveClinic("Suspended", km: 1, status: ClinicStatus.Suspended);
        var silent = await _data.SaveDoctor(clinic, category, fee: 300);
        var open = await _data.SaveDoctor(clinic, category, contactPublic: true);
        await _data.SaveLink(closed, silent);
        await _data.SaveLink(await _data.SaveClinic("Left", km: 1), silent, AffiliationStatus.Ended);

        var page = await Read($"public/doctors/dr-{silent}");

        Assert.Equal(
            [
                "awards", "bio", "category", "clinics", "consultationFee", "contactNumber", "education", "experienceYears",
                "hiddenReviewCount", "id", "languages", "links", "name", "nextFreeAt", "qualification", "ratingAverage", "ratingCount",
                "registrationCouncil", "registrationNumber", "slug", "specialisation",
            ],
            Fields(page));
        Assert.Equal(silent.ToString(), page.GetProperty("registrationNumber").GetString());
        Assert.Equal(300, page.GetProperty("consultationFee").GetInt32());
        Assert.Equal(JsonValueKind.Null, page.GetProperty("contactNumber").ValueKind);
        var card = Assert.Single(page.GetProperty("clinics").EnumerateArray());
        Assert.Equal("First", card.GetProperty("name").GetString());
        Assert.Equal(2, card.GetProperty("doctorCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, card.GetProperty("distanceKm").ValueKind);
        Assert.Equal("+916000000009", (await Read($"public/doctors/dr-{open}")).GetProperty("contactNumber").GetString());
    }

    [Fact]
    public async Task Pages_OfAnythingThatIsNotPublic_AreNotFound()
    {
        var category = await _data.SaveCategory("Dentist", sortOrder: 1);
        var paths = new List<string> { "public/clinics/nothing", "public/doctors/nothing" };
        var clinic = await _data.SaveClinic("First", km: 1);
        foreach (var status in Enum.GetValues<ClinicStatus>().Where(status => status != ClinicStatus.Active))
        {
            var hidden = await _data.SaveClinic("Hidden", km: 1, status: status);
            var doctor = await _data.SaveDoctor(hidden, category);
            paths.Add($"public/clinics/clinic-{hidden}");
            paths.Add($"public/doctors/dr-{doctor}/slots?clinicId={hidden}&date=2026-12-24");
        }

        foreach (var status in Enum.GetValues<VerificationStatus>().Where(status => status != VerificationStatus.Verified))
        {
            var doctor = await _data.SaveDoctor(clinic, category, status);
            paths.Add($"public/doctors/dr-{doctor}");
            paths.Add($"public/doctors/dr-{doctor}/slots?clinicId={clinic}&date=2026-12-24");
        }

        foreach (var link in Enum.GetValues<AffiliationStatus>().Where(status => status != AffiliationStatus.Active))
        {
            var doctor = await _data.SaveDoctor(clinic, category, link: link);
            paths.Add($"public/doctors/dr-{doctor}/slots?clinicId={clinic}&date=2026-12-24");
        }

        foreach (var path in paths)
        {
            using var response = await Get(path);
            await ApiErrorTests.ReadError(response, HttpStatusCode.NotFound, "NOT_FOUND");
        }
    }

    [Fact]
    public async Task FreeSlots_AreTheFreeOnesOfThatIndiaDateAndClinic_InOrder()
    {
        var category = await _data.SaveCategory("Dentist", sortOrder: 1);
        var first = await _data.SaveClinic("First", km: 1);
        var second = await _data.SaveClinic("Second", km: 1);
        var doctor = await _data.SaveDoctor(first, category);
        await _data.SaveLink(second, doctor);
        var midnight = new DateTime(2026, 12, 24, 18, 30, 0, DateTimeKind.Utc);
        var late = await _data.SaveSlot(first, doctor, midnight.AddMinutes(-10));
        var soon = await _data.SaveSlot(first, doctor, Now.AddMinutes(10));
        var expired = await _data.SaveSlot(first, doctor, Now.AddMinutes(20), SlotStatus.Held, holdExpiresAt: Now);
        await _data.SaveSlot(first, doctor, Now.AddMinutes(-10));
        await _data.SaveSlot(first, doctor, Now.AddMinutes(30), SlotStatus.Held, holdExpiresAt: Now.AddMinutes(1));
        await _data.SaveSlot(first, doctor, Now.AddMinutes(40), SlotStatus.Booked);
        await _data.SaveSlot(second, doctor, Now.AddMinutes(50));
        var tomorrow = await _data.SaveSlot(first, doctor, midnight);

        Assert.Equal([soon, expired, late], await Slots(doctor, first, "2026-12-24"));
        Assert.Equal([tomorrow], await Slots(doctor, first, "2026-12-25"));
        Assert.Empty(await Slots(doctor, first, "2026-12-23"));
        Assert.Empty(await Slots(doctor, first, "0001-01-01"));
        Assert.Empty(await Slots(doctor, first, "9999-12-31"));
        var slot = (await Read($"public/doctors/dr-{doctor}/slots?clinicId={first}&date=2026-12-25"))[0];
        Assert.Equal(["endAt", "id", "startAt"], Fields(slot));
        Assert.Equal(midnight, slot.GetProperty("startAt").GetDateTime().ToUniversalTime());
    }

    [Theory]
    [InlineData("clinicId=65f0c0ffee65f0c0ffee65aa", "date")]
    [InlineData("date=2026-12-24", "clinicId")]
    [InlineData("clinicId=65f0c0ffee65f0c0ffee65aa&date=today", "date")]
    public async Task FreeSlots_WithWrongInput_AreRefused(string query, string field)
    {
        using var response = await Get($"public/doctors/dr-asha-sen/slots?{query}");

        var error = await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.True(error.GetProperty("fields").TryGetProperty(field, out _), error.ToString());
    }

    /// <summary>As in <see cref="SearchTests"/>: the profiler of MongoDB keeps the plan of every query that really ran.</summary>
    [Fact]
    public async Task EveryQuery_UsesAnIndex_AndReadsFewSlots()
    {
        var category = await _data.SaveCategory("Dentist", sortOrder: 1);
        var clinic = await _data.SaveClinic("First", km: 1);
        var doctor = await _data.SaveDoctor(clinic, category, fee: 100, ratingSum: 5, ratingCount: 1);
        for (var i = 1; i <= 200; i++)
        {
            await _data.SaveSlot(clinic, doctor, Now.AddMinutes(10 * i), i <= 100 ? SlotStatus.Booked : SlotStatus.Open);
        }

        await _database.RunCommandAsync<BsonDocument>(new BsonDocument("profile", 2), cancellationToken: Cancel);
        await Search($"categoryId={category}&maxFee=300&minRating=4&available=week");
        await Read($"public/clinics/clinic-{clinic}");
        await Read($"public/doctors/dr-{doctor}");
        await Read($"public/doctors/dr-{doctor}/slots?clinicId={clinic}&date=2026-12-25");
        await _database.RunCommandAsync<BsonDocument>(new BsonDocument("profile", 0), cancellationToken: Cancel);

        var plans = (await _database.GetCollection<BsonDocument>("system.profile")
                .Find(Builders<BsonDocument>.Filter.Exists("planSummary")).ToListAsync(Cancel))
            .Where(query => !query["ns"].AsString.EndsWith(".categories", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(plans);
        Assert.All(plans, query => Assert.DoesNotContain("COLLSCAN", query.ToJson(), StringComparison.Ordinal));

        // The next free time is one slot, however many are booked before it or free after it.
        var next = plans.Where(query => query["command"].ToJson().Contains("$lookup", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(next);
        Assert.All(next, query => Assert.InRange(query["docsExamined"].ToInt32(), 1, 10));
    }

    private async Task Clinic(string name, double km, params (ObjectId Category, int? Fee, int RatingOfTen, DateTime? FreeAt)[] doctors)
    {
        var clinic = await _data.SaveClinic(name, km);
        foreach (var (category, fee, ratingOfTen, freeAt) in doctors)
        {
            var doctor = await _data.SaveDoctor(
                clinic, category, fee: fee, ratingSum: ratingOfTen, ratingCount: ratingOfTen == 0 ? 0 : 10);
            if (freeAt is { } startAt)
            {
                await _data.SaveSlot(clinic, doctor, startAt);
            }
        }
    }

    private async Task<int> RefreshRanking()
    {
        using var refresher = ActivatorUtilities.CreateInstance<RankingRefresher>(_worker);
        return await refresher.RefreshAsync(Cancel);
    }

    private async Task<(List<string> Names, int Pages)> AllPages(string query)
    {
        var (names, pages) = (new List<string>(), 0);
        string? cursor = null;
        do
        {
            var page = await Search($"{query}{(cursor is null ? "" : $"&cursor={cursor}")}");
            names.AddRange(Names(page));
            cursor = page.GetProperty("nextCursor").GetString();
            pages++;
        }
        while (cursor is not null && pages < 20);

        return (names, pages);
    }

    private async Task<List<ObjectId>> Slots(ObjectId doctor, ObjectId clinic, string date) =>
        [.. (await Read($"public/doctors/dr-{doctor}/slots?clinicId={clinic}&date={date}"))
            .EnumerateArray().Select(slot => ObjectId.Parse(slot.GetProperty("id").GetString()))];

    private static List<JsonElement> Items(JsonElement answer) => [.. answer.GetProperty("items").EnumerateArray()];

    private static List<string> Names(JsonElement answer) => [.. Items(answer).Select(item => item.GetProperty("name").GetString()!)];

    private static IEnumerable<string> Fields(JsonElement answer) =>
        answer.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal);

    private Task<JsonElement> Search(string query) => Read($"search/clinics?pinCode={Pin}&{query}");

    private async Task<JsonElement> Read(string path)
    {
        using var response = await Get(path);
        Assert.True(response.IsSuccessStatusCode, $"{path}: {await response.Content.ReadAsStringAsync(Cancel)}");
        Assert.True(response.Headers.CacheControl!.NoStore);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private Task<HttpResponseMessage> Get(string path) => _client.GetAsync(new Uri($"/api/v1/{path}", UriKind.Relative), Cancel);

    private Task<List<BsonDocument>> All(string collection) =>
        _database.GetCollection<BsonDocument>(collection).Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(Cancel);
}
