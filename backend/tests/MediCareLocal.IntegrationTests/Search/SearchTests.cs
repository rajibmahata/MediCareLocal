using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Search;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MediCareLocal.IntegrationTests.Search;

/// <summary>QA-SEARCH-01 and QA-SEARCH-04, through HTTP and with the real database. All places are invented.</summary>
public sealed class SearchTests : IAsyncLifetime
{
    private const string Pin = "700091";

    // The centre of the PIN code. One kilometre to the north is this many degrees.
    private const double Latitude = 22.5;
    private const double Longitude = 88.4;
    private const double DegreesPerKm = 1 / 111.195;

    private readonly ApiFactory _api;
    private HttpClient _client = null!;
    private IMongoDatabase _database = null!;

    public SearchTests(SharedDependencies shared)
    {
        var settings = shared.Settings;
        settings["Mongo:Database"] = $"test-{Guid.NewGuid():N}";
        _api = new ApiFactory(settings);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _client = _api.CreateClient();
        _database = _api.Services.GetRequiredService<IMongoDatabase>();
        await SaveArea(Pin, "Lake Town", km: 0);
    }

    public async ValueTask DisposeAsync()
    {
        await _database.Client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName, CancellationToken.None);
        _client.Dispose();
        await _api.DisposeAsync();
    }

    [Fact]
    public async Task Search_ByPin_ReturnsOnlyActiveClinicsInRange_NearestFirst()
    {
        await SaveClinic("Far But Wide", km: 9, pinCode: "700050", radiusKm: 10);
        await SaveClinic("Near", km: 2, pinCode: "700050");
        await SaveClinic("Out Of Range", km: 6, pinCode: "700050", radiusKm: 5);
        foreach (var status in Enum.GetValues<ClinicStatus>().Where(status => status != ClinicStatus.Active))
        {
            await SaveClinic($"Status {status}", km: 1, status: status);
            await SaveClinic($"Neighbour {status}", km: 1, pinCode: "700050", status: status);
        }

        var answer = await Search($"pinCode={Pin}");

        Assert.Equal(["Near", "Far But Wide"], Names(answer));
        Assert.Equal([2, 9], Items(answer).Select(item => item.GetProperty("distanceKm").GetDouble()));
        Assert.Empty(answer.GetProperty("nearestAreas").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, answer.GetProperty("matchedArea").ValueKind);
    }

    [Fact]
    public async Task Search_ByPin_FindsItsOwnClinicsAlsoOutsideTheirRadius()
    {
        await SaveClinic("Edge Of The PIN", km: 8, radiusKm: 1);
        await SaveClinic("Wrong Centre In The Directory", km: 300, radiusKm: 1);

        Assert.Equal(["Edge Of The PIN", "Wrong Centre In The Directory"], Names(await Search($"pinCode={Pin}")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Search_ByAPinWithoutAKnownPlace_FindsItsOwnClinicsWithoutADistance(bool isInDirectory)
    {
        if (isInDirectory)
        {
            await SaveArea("700777", "Unlocated", km: null);
        }

        await SaveClinic("Own", km: 1, pinCode: "700777");
        await SaveClinic("Other", km: 1);

        var card = Assert.Single(Items(await Search("pinCode=700777")));

        Assert.Equal("Own", card.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, card.GetProperty("distanceKm").ValueKind);
    }

    [Fact]
    public async Task Search_ByLocation_MeasuresFromThatPoint()
    {
        await SaveClinic("South", km: -3);
        await SaveClinic("North", km: 3);

        var answer = await Search(At(km: 2));

        // South is 5 km away, which is a little outside its radius.
        Assert.Equal(["North"], Names(answer));
        Assert.Equal(1, Items(answer)[0].GetProperty("distanceKm").GetDouble());
    }

    [Fact]
    public async Task Search_CountsVerifiedDoctorsWithAnActiveLink_AndNamesVisibleSpecialtiesOnce()
    {
        var dentist = await SaveCategory("Dentist", sortOrder: 2);
        var childDoctor = await SaveCategory("Child doctor", sortOrder: 1);
        var hidden = await SaveCategory("Hidden", sortOrder: 0, active: false);
        var clinic = await SaveClinic("First", km: 1);
        await SaveClinic("Without Doctors", km: 2);
        foreach (var category in new[] { dentist, dentist, childDoctor, hidden })
        {
            await SaveDoctor(clinic, category);
        }

        var notShown = await SaveCategory("Not shown", sortOrder: 3);
        foreach (var status in Enum.GetValues<VerificationStatus>().Where(status => status != VerificationStatus.Verified))
        {
            await SaveDoctor(clinic, notShown, status);
        }

        foreach (var link in Enum.GetValues<AffiliationStatus>().Where(status => status != AffiliationStatus.Active))
        {
            await SaveDoctor(clinic, notShown, link: link);
        }

        var items = Items(await Search($"pinCode={Pin}"));

        Assert.Equal([4, 0], items.Select(item => item.GetProperty("doctorCount").GetInt32()));
        Assert.Equal(
            ["Child doctor", "Dentist"],
            items[0].GetProperty("specialties").EnumerateArray().Select(name => name.GetProperty("en").GetString()));
        Assert.Empty(items[1].GetProperty("specialties").EnumerateArray());
    }

    [Fact]
    public async Task Search_AnswersWithNothingElseAboutAClinic()
    {
        await SaveClinic("First", km: 1);

        var card = Items(await Search($"pinCode={Pin}"))[0];

        Assert.Equal(
            ["distanceKm", "doctorCount", "id", "name", "slug", "specialties"],
            card.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("pinCode=" + Pin)]
    [InlineData("area=Lake%20Town")]
    [InlineData("pinCode=700888")]
    public async Task Search_InPages_ReturnsEveryClinicOnce(string query)
    {
        // Own clinics of the PIN code and others, several at the same place.
        var pinCode = query.EndsWith("700888", StringComparison.Ordinal) ? "700888" : Pin;
        var expected = new List<string>();
        for (var i = 0; i < 9; i++)
        {
            var isNeighbour = i % 2 == 0 && pinCode == Pin;
            await SaveClinic($"Clinic {i}", km: 1 + (i / 4), pinCode: isNeighbour ? "700050" : pinCode);
            expected.Add($"Clinic {i}");
        }

        var found = new List<string>();
        string? cursor = null;
        do
        {
            var page = await Search($"{query}&limit=2{(cursor is null ? "" : $"&cursor={cursor}")}");
            Assert.InRange(Names(page).Count, 1, 2);
            found.AddRange(Names(page));
            cursor = page.GetProperty("nextCursor").GetString();
        }
        while (cursor is not null);

        Assert.Equal(expected, found.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Search_ByAreaName_IgnoresCapitals_AndSaysWhichAreaItMeans()
    {
        await SaveClinic("First", km: 1);

        var answer = await Search("area=lake%20town");

        Assert.Equal(["First"], Names(answer));
        var area = answer.GetProperty("matchedArea");
        Assert.Equal(Pin, area.GetProperty("pinCode").GetString());
        Assert.Equal("Lake Town", area.GetProperty("area").GetString());
        Assert.Equal("Example District", area.GetProperty("district").GetString());
    }

    [Fact]
    public async Task Search_ByANameThatManyPlacesShare_PicksTheOneWithClinics()
    {
        for (var i = 0; i < 30; i++)
        {
            await SaveArea($"4000{i:00}", "Rampur", km: 1000 + i);
        }

        // It comes first in the directory, but nobody may see its clinic yet.
        await SaveClinic("Pending", km: 1000, pinCode: "400000", status: ClinicStatus.Pending);
        await SaveArea("700092", "Rampur", km: 20);
        await SaveClinic("Clinic In Rampur", km: 20, pinCode: "700092");

        var answer = await Search("area=Rampur");

        Assert.Equal(["Clinic In Rampur"], Names(answer));
        Assert.Equal("700092", answer.GetProperty("matchedArea").GetProperty("pinCode").GetString());
    }

    [Fact]
    public async Task Search_ByPartOfAName_PrefersTheBetterNameToTheOneWithClinics()
    {
        await SaveArea("700064", "Salt Lake City", km: 1);
        await SaveArea("400001", "Old Salt Lake", km: 1000);
        await SaveClinic("Near The City", km: 2);
        await SaveClinic("Far Away", km: 1000, pinCode: "400001");

        Assert.Equal(["Near The City"], Names(await Search("area=Salt%20Lake")));
        Assert.Equal(["Far Away"], Names(await Search("area=old%20salt")));
        Assert.Equal(["Far Away"], Names(await Search("area=lake%20old")));
    }

    [Fact]
    public async Task Search_ByAreaName_StaysAtTheSamePlaceOnTheNextPage()
    {
        await SaveArea("700064", "Rampur", km: 0);
        await SaveArea("700065", "Rampur", km: 500);
        await SaveClinic("Own", km: 1, pinCode: "700064");
        await SaveClinic("Neighbour", km: 2, pinCode: "700050");
        await SaveClinic("Other Rampur", km: 503, pinCode: "700065");
        var cursor = (await Search("area=Rampur&limit=1")).GetProperty("nextCursor").GetString();
        await _database.GetCollection<BsonDocument>("clinics").UpdateOneAsync(
            new BsonDocument("name", "Own"), Builders<BsonDocument>.Update.Set("status", "SUSPENDED"), cancellationToken: Cancel);

        Assert.Equal(["Neighbour"], Names(await Search($"area=Rampur&limit=1&cursor={cursor}")));
    }

    [Fact]
    public async Task Search_ByLocation_GivesTheDatabaseNoExactPlace()
    {
        await _database.RunCommandAsync<BsonDocument>(new BsonDocument("profile", 2), cancellationToken: Cancel);
        await Search("lat=22.5123456&lng=88.4123456");
        await _database.RunCommandAsync<BsonDocument>(new BsonDocument("profile", 0), cancellationToken: Cancel);

        var queries = (await _database.GetCollection<BsonDocument>("system.profile")
            .Find(FilterDefinition<BsonDocument>.Empty).ToListAsync(Cancel)).ToJson();
        Assert.Contains("22.512", queries, StringComparison.Ordinal);
        Assert.DoesNotContain("22.5123", queries, StringComparison.Ordinal);
        Assert.DoesNotContain("88.4123", queries, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Search_ByAnUnknownArea_FindsNothingAndNoAreas()
    {
        await SaveClinic("First", km: 1);

        var answer = await Search("area=Atlantis");

        Assert.Empty(Items(answer));
        Assert.Empty(answer.GetProperty("nearestAreas").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, answer.GetProperty("matchedArea").ValueKind);
    }

    [Fact]
    public async Task Search_WithoutClinics_OffersTheNearestAreasThatHaveSome()
    {
        await SaveArea("700060", "Second Area", km: 40);
        await SaveArea("700060", "Second Area Old Post Office", km: 47);
        await SaveArea("700070", "Third Area", km: 60);
        await SaveArea("700080", "Without Clinics", km: 10);
        await SaveArea("700081", "Only Pending", km: 11);
        await SaveClinic("Third", km: 60, pinCode: "700070");
        await SaveClinic("Second", km: 41, pinCode: "700060");
        await SaveClinic("Second B", km: 42, pinCode: "700060");
        await SaveClinic("Not In The Directory", km: 80, pinCode: "700099");
        await SaveClinic("Pending", km: 11, pinCode: "700081", status: ClinicStatus.Pending);

        foreach (var query in new[] { $"pinCode={Pin}", "area=Lake%20Town", At(km: 0) })
        {
            var answer = await Search(query);

            Assert.Empty(Items(answer));
            var areas = answer.GetProperty("nearestAreas").EnumerateArray().ToList();
            Assert.Equal(["700060", "700070", "700099"], areas.Select(area => area.GetProperty("pinCode").GetString()));
            Assert.Equal(["Second Area", "Third Area", "Kolkata"], areas.Select(area => area.GetProperty("area").GetString()));
            Assert.Equal([41, 60, 80], areas.Select(area => area.GetProperty("distanceKm").GetDouble()));

            // Every area that is offered has clinics when it is searched.
            foreach (var pinCode in areas.Select(area => area.GetProperty("pinCode").GetString()))
            {
                Assert.NotEmpty(Items(await Search($"pinCode={pinCode}")));
            }
        }
    }

    [Fact]
    public async Task Search_ByAPinThatDoesNotExist_OffersAreasNearPinsThatLookLikeIt()
    {
        await SaveArea("700060", "Second Area", km: 40);
        await SaveClinic("Second", km: 40, pinCode: "700060");

        var area = Assert.Single((await Search("pinCode=700999")).GetProperty("nearestAreas").EnumerateArray());

        // The place is a guess, so no distance is shown.
        Assert.Equal("700060", area.GetProperty("pinCode").GetString());
        Assert.False(area.TryGetProperty("distanceKm", out _));
    }

    [Fact]
    public async Task Search_AfterTheLastPage_OffersNoAreas()
    {
        for (var i = 0; i < 2; i++)
        {
            await SaveClinic($"Clinic {i}", km: 1);
        }

        var cursor = (await Search($"pinCode={Pin}&limit=1")).GetProperty("nextCursor").GetString();
        await _database.GetCollection<BsonDocument>("clinics").UpdateManyAsync(
            FilterDefinition<BsonDocument>.Empty, Builders<BsonDocument>.Update.Set("status", "SUSPENDED"), cancellationToken: Cancel);

        var answer = await Search($"pinCode={Pin}&limit=1&cursor={cursor}");

        Assert.Empty(Items(answer));
        Assert.Empty(answer.GetProperty("nearestAreas").EnumerateArray());
    }

    [Theory]
    [InlineData("", "pinCode")]
    [InlineData("pinCode=700091&area=Lake", "pinCode")]
    [InlineData("pinCode=700091&lat=22.5&lng=88.4", "pinCode")]
    [InlineData("pinCode=070091", "pinCode")]
    [InlineData("pinCode=70009", "pinCode")]
    [InlineData("area=a", "area")]
    [InlineData("area=%20%20a%20%20", "area")]
    [InlineData("lat=22.5", "lng")]
    [InlineData("lng=88.4", "lat")]
    [InlineData("lat=88.4&lng=22.5", "lat")]
    [InlineData("lat=NaN&lng=88.4", "lat")]
    [InlineData("lat=north&lng=88.4", "lat")]
    [InlineData("pinCode=700091&limit=0", "limit")]
    [InlineData("pinCode=700091&limit=51", "limit")]
    [InlineData("pinCode=700091&cursor=nonsense", "cursor")]
    [InlineData("pinCode=700091&cursor=TmFOfDEyMw", "cursor")]
    public async Task Search_WithWrongInput_IsRefusedAndNamesTheField(string query, string field)
    {
        using var response = await _client.GetAsync(new Uri($"/api/v1/search/clinics?{query}", UriKind.Relative), Cancel);

        var error = await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.True(error.GetProperty("fields").TryGetProperty(field, out _), error.ToString());
    }

    [Fact]
    public async Task Search_WithAVeryLongArea_IsRefused()
    {
        foreach (var path in new[] { "clinics?area=", "areas?q=" })
        {
            using var response = await _client.GetAsync(new Uri($"/api/v1/search/{path}{new string('a', 81)}", UriKind.Relative), Cancel);
            await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        }
    }

    [Fact]
    public async Task Suggest_PutsNamesThatStartWithTheTextFirst_ThenWordsInside()
    {
        await SaveArea("700010", "Old Salt Lake", km: 1);
        await SaveArea("700011", "Salt Lake City", km: 1);
        await SaveArea("700012", "Salt Lake", km: 1);
        await SaveArea("700013", "Basalt Lake", km: 1);
        await SaveArea("700014", "Salt Hill", km: 1);

        Assert.Equal(["Salt Lake", "Salt Lake City", "Old Salt Lake", "Basalt Lake"], await Suggest("sALT lake"));
        Assert.Equal(["Salt Hill", "Salt Lake", "Salt Lake City", "Old Salt Lake"], await Suggest("salt"));
        Assert.Equal(["Salt Lake", "Salt Lake City", "Old Salt Lake"], await Suggest("salt la"));
    }

    [Fact]
    public async Task Suggest_FindsPinCodesAndDistricts()
    {
        await SaveArea("700010", "Second", km: 1);

        Assert.Equal(["Second"], await Suggest("70001"));
        Assert.Equal(["Lake Town"], await Suggest(Pin));
        Assert.Equal(["Lake Town", "Second"], (await Suggest("example")).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Suggest_ReturnsAtMostTen_AndHasNoDistances()
    {
        for (var i = 0; i < 12; i++)
        {
            await SaveArea($"7001{i:00}", $"Hill {i:00}", km: 1);
        }

        var areas = await Read("areas?q=hill");

        Assert.Equal(10, areas.GetArrayLength());
        Assert.Equal(["area", "district", "pinCode"], areas[0].EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("-lake")]
    [InlineData("%22lake%22")]
    [InlineData("lake%22%20-%22town")]
    [InlineData("^.*a")]
    [InlineData("%5C%22a")]
    [InlineData("$where")]
    [InlineData("%EF%BF%BFa")]
    public async Task Suggest_TreatsSignsAsText(string text)
    {
        // The sign in front of a word is not a "without this word".
        Assert.All(await Suggest(text), name => Assert.Equal("Lake Town", name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?q=")]
    [InlineData("?q=a")]
    [InlineData("?q=%22-%22")]
    [InlineData("?q=%E2%80%8B%E2%80%8B")]
    public async Task Suggest_WithoutTwoCharacters_IsRefused(string query)
    {
        using var response = await _client.GetAsync(new Uri($"/api/v1/search/areas{query}", UriKind.Relative), Cancel);

        await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Search_OverTheRateLimit_Is429()
    {
        await using var api = _api.WithWebHostBuilder(host => host.UseSetting("RateLimits:search:Requests", "1"));
        using var client = api.CreateClient();
        using var allowed = await client.GetAsync(new Uri($"/api/v1/search/clinics?pinCode={Pin}", UriKind.Relative), Cancel);

        using var refused = await client.GetAsync(new Uri("/api/v1/search/areas?q=lake", UriKind.Relative), Cancel);

        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        await ApiErrorTests.ReadError(refused, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
    }

    /// <summary>The profiler of MongoDB keeps the explain() of every query that really ran.</summary>
    [Fact]
    public async Task EveryQuery_UsesAnIndex()
    {
        var category = await SaveCategory("Dentist", sortOrder: 1);
        for (var i = 0; i < 30; i++)
        {
            await SaveArea($"7002{i:00}", $"Hill {i:00}", km: 100 + i);
            await SaveDoctor(await SaveClinic($"Clinic {i}", km: 100 + i, pinCode: $"7002{i:00}"), category);
        }

        await SaveDoctor(await SaveClinic("Near", km: 1), category);
        await _database.RunCommandAsync<BsonDocument>(new BsonDocument("profile", 2), cancellationToken: Cancel);
        foreach (var query in new[] { $"pinCode={Pin}", "area=Lake%20Town", At(km: 1), At(km: 40), "pinCode=700999" })
        {
            await Search(query);
        }

        await Suggest("hill");
        await Suggest("7002");
        await _database.RunCommandAsync<BsonDocument>(new BsonDocument("profile", 0), cancellationToken: Cancel);

        var queries = await _database.GetCollection<BsonDocument>("system.profile")
            .Find(Builders<BsonDocument>.Filter.Exists("planSummary")).ToListAsync(Cancel);

        // The few categories are always read together.
        var plans = queries.Where(query => !query["ns"].AsString.EndsWith(".categories", StringComparison.Ordinal)).ToList();
        foreach (var collection in new[] { "clinics", "pinCodes", "affiliations", "doctors" })
        {
            Assert.Contains(plans, query => query["ns"].AsString.EndsWith($".{collection}", StringComparison.Ordinal));
        }

        Assert.Contains(plans, query => query["planSummary"].AsString.Contains("GEO_NEAR_2DSPHERE", StringComparison.Ordinal));
        Assert.All(plans, query => Assert.DoesNotContain("COLLSCAN", query.ToJson(), StringComparison.Ordinal));

        // A search in one PIN code does not read the clinics that are far away.
        var first = plans.First(query => query["planSummary"].AsString.Contains("GEO_NEAR_2DSPHERE", StringComparison.Ordinal));
        Assert.InRange(first["docsExamined"].ToInt32(), 0, 5);
    }

    private static string At(double km) => string.Create(
        CultureInfo.InvariantCulture, $"lat={Latitude + (km * DegreesPerKm)}&lng={Longitude}");

    private static GeoJsonPoint<GeoJson2DGeographicCoordinates> Point(double km) =>
        GeoJson.Point(GeoJson.Geographic(Longitude, Latitude + (km * DegreesPerKm)));

    private static List<JsonElement> Items(JsonElement answer) => [.. answer.GetProperty("items").EnumerateArray()];

    private static List<string> Names(JsonElement answer) => [.. Items(answer).Select(item => item.GetProperty("name").GetString()!)];

    private Task<JsonElement> Search(string query) => Read($"clinics?{query}");

    private async Task<List<string>> Suggest(string text) =>
        [.. (await Read($"areas?q={text}")).EnumerateArray().Select(area => area.GetProperty("area").GetString()!)];

    private async Task<JsonElement> Read(string path)
    {
        using var response = await _client.GetAsync(new Uri($"/api/v1/search/{path}", UriKind.Relative), Cancel);
        Assert.True(response.IsSuccessStatusCode, $"{path}: {await response.Content.ReadAsStringAsync(Cancel)}");
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private Task SaveArea(string pinCode, string name, double? km) => Save(PinCodeDocument.Collection, new PinCodeDocument
    {
        Id = NewId(),
        PinCode = pinCode,
        Area = name,
        District = "Example District",
        State = "West Bengal",
        Location = km is { } distance ? Point(distance) : null,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow,
    });

    private async Task<ObjectId> SaveClinic(
        string name, double km, string pinCode = Pin, double radiusKm = 4.9, ClinicStatus status = ClinicStatus.Active)
    {
        var id = NewId();
        await Save(ClinicDocument.Collection, new ClinicDocument
        {
            Id = id,
            Name = name,
            Slug = $"clinic-{id}",
            Email = "clinic@example.com",
            Phone = "+916000000001",
            Address = new ClinicAddress("1 Example Road", null, "Kolkata", "Kolkata", "West Bengal"),
            PinCode = pinCode,
            Location = Point(km),
            ServiceRadiusKm = radiusKm,
            OpeningHours = [],
            Languages = [],
            Facilities = [],
            Status = status,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        return id;
    }

    private async Task<ObjectId> SaveCategory(string name, int sortOrder, bool active = true)
    {
        var id = NewId();
        await Save(CategoryDocument.Collection, new CategoryDocument
        {
            Id = id,
            Name = new Dictionary<string, string> { ["en"] = name },
            Description = new Dictionary<string, string> { ["en"] = name },
            Active = active,
            SortOrder = sortOrder,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        return id;
    }

    private async Task SaveDoctor(
        ObjectId clinicId,
        ObjectId categoryId,
        VerificationStatus status = VerificationStatus.Verified,
        AffiliationStatus link = AffiliationStatus.Active)
    {
        var id = NewId();
        await Save(DoctorDocument.Collection, new DoctorDocument
        {
            Id = id,
            Name = "Dr Asha Sen",
            Slug = $"dr-{id}",
            CategoryId = categoryId,
            Qualification = "MBBS",
            ExperienceYears = 5,
            RegistrationNumber = id.ToString(),
            RegistrationCouncil = "WBMC",
            RegistrationKey = $"WBMC:{id}",
            Education = [],
            Awards = [],
            Links = [],
            Languages = [],
            VerificationStatus = status,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        await Save(AffiliationDocument.Collection, new AffiliationDocument
        {
            Id = NewId(),
            ClinicId = clinicId,
            DoctorId = id,
            Status = link,
            RequestedBy = NewId(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
    }

    private static ObjectId NewId() => ObjectId.Parse(EntityId.New());

    private Task Save<T>(string collection, T document) =>
        _database.GetCollection<T>(collection).InsertOneAsync(document, cancellationToken: Cancel);
}
