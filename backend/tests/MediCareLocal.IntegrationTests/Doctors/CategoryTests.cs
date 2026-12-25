using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MediCareLocal.Application.Auth;
using MediCareLocal.Domain.Auth;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests.Doctors;

/// <summary>QA-DOC-01 and the rules of the category tree, through HTTP and with the real database.</summary>
public sealed class CategoryTests : IAsyncLifetime
{
    private const string Admin = "/admin/categories";
    private const string AdminId = "65f0c0ffee65f0c0ffee65f1";
    private const string Unknown = "65f0c0ffee65f0c0ffee65ff";
    private const string FirstStarter = "676a00000000000000000001";

    private readonly ApiFactory _api;
    private readonly MongoClient _mongo;
    private readonly IMongoDatabase _database;
    private HttpClient _client = null!;
    private string _admin = null!;

    public CategoryTests(SharedDependencies shared)
    {
        var settings = shared.Settings;
        settings["Mongo:Database"] = $"test-{Guid.NewGuid():N}";
        _api = new ApiFactory(settings);
        _mongo = new MongoClient(settings["Mongo:ConnectionString"]);
        _database = _mongo.GetDatabase(settings["Mongo:Database"]);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _client = _api.CreateClient();
        _admin = Token(UserRole.Admin, AdminPermissions.Settings);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _api.DisposeAsync();
        await _mongo.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);
        _mongo.Dispose();
    }

    [Fact]
    public async Task List_IsOpenToEveryone_AndHasTheTextsByLanguage()
    {
        var categories = await List("/categories", token: null);

        Assert.Equal(10, categories.Count);
        var first = categories[0];
        Assert.Equal(FirstStarter, Id(first));
        Assert.Equal(["en", "hi", "bn"], first.GetProperty("name").EnumerateObject().Select(text => text.Name));
        Assert.Equal("General Physician", first.GetProperty("name").GetProperty("en").GetString());
        Assert.Equal("Fever, cough, cold and general health", first.GetProperty("description").GetProperty("en").GetString());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("parentId").ValueKind);
    }

    [Fact]
    public async Task List_PutsSubcategoriesAfterTheirParent_InSortOrder()
    {
        var parent = await Create(Input("Parent", sortOrder: 5));
        var second = await Create(Input("Second", parent, sortOrder: 2));
        var first = await Create(Input("First", parent, sortOrder: 1));

        var ids = (await List("/categories", token: null)).Select(Id).ToList();

        Assert.Equal([parent, first, second, FirstStarter], ids.Take(4));
        Assert.Equal(13, ids.Count);
    }

    [Fact]
    public async Task List_HidesInactiveCategoriesAndTheirSubcategories_ExceptFromAdmins()
    {
        var parent = await Create(Input("Parent"));
        var child = await Create(Input("Child", parent));
        await Update(parent, Input("Parent", active: false));

        var open = (await List("/categories", token: null)).Select(Id).ToList();
        var all = await List(Admin, _admin);

        Assert.DoesNotContain(parent, open);
        Assert.DoesNotContain(child, open);
        Assert.False(all.Single(category => Id(category) == parent).GetProperty("active").GetBoolean());
        Assert.True(all.Single(category => Id(category) == child).GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task Create_SavesTrimmedTextsAndAnAuditRecordWithoutValues()
    {
        using var response = await Send(HttpMethod.Post, Admin, _admin, new
        {
            name = new { en = "  Physiotherapist ", hi = "फ़िज़ियोथेरेपिस्ट", bn = " " },
            description = new { en = "Movement and exercise" },
            parentId = FirstStarter,
            active = true,
            sortOrder = 7,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        var stored = await Stored(Id(created));
        Assert.Equal(new BsonDocument { ["en"] = "Physiotherapist", ["hi"] = "फ़िज़ियोथेरेपिस्ट" }, stored["name"]);
        Assert.Equal(new BsonDocument("en", "Movement and exercise"), stored["description"]);
        Assert.Equal(ObjectId.Parse(FirstStarter), stored["parentId"]);
        Assert.Equal(7, stored["sortOrder"]);
        Assert.Equal(["en", "hi"], created.GetProperty("name").EnumerateObject().Select(text => text.Name));

        var audit = Assert.Single(await Audits(Id(created)));
        Assert.Equal("CATEGORY_CREATED", audit["action"]);
        Assert.Equal(ObjectId.Parse(AdminId), audit["actorId"]);
        Assert.DoesNotContain("Physio", audit.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_ReplacesTheFields_AndAuditsOnlyWhatChanged()
    {
        var id = await Create(Input("Before", sortOrder: 3));

        var updated = await Update(id, Input("After", sortOrder: 4));

        Assert.Equal("After", updated.GetProperty("name").GetProperty("en").GetString());
        Assert.Equal("After", (await Stored(id))["name"]["en"]);
        var audit = Assert.Single(await Audits(id), entry => entry["action"] == "CATEGORY_UPDATED");
        Assert.Equal(["name", "sortOrder"], audit["changedFields"].AsBsonArray.Select(field => field.AsString));
    }

    [Fact]
    public async Task Update_WithTheSameValues_WritesNothing()
    {
        var parent = await Create(Input("Parent"));
        var id = await Create(Input("Same", parent));
        var before = await Stored(id);

        await Update(id, Input("Same", parent));

        Assert.Equal(before, await Stored(id));
        Assert.Single(await Audits(id));
    }

    [Theory]
    [InlineData("name.en", " ", "Text", 0)]
    [InlineData("description.en", "Name", "", 0)]
    [InlineData("name.en", "81", "Text", 0)]
    [InlineData("description.en", "Name", "301", 0)]
    [InlineData("sortOrder", "Name", "Text", -1)]
    [InlineData("sortOrder", "Name", "Text", 10_000)]
    public async Task Save_WithAWrongField_IsRefused(string field, string name, string description, int sortOrder)
    {
        static string Text(string value) => int.TryParse(value, out var length) ? new string('x', length) : value;
        var input = new { name = new { en = Text(name) }, description = new { en = Text(description) }, parentId = (string?)null, active = true, sortOrder };

        await AssertRefused(HttpMethod.Post, Admin, input, field);
        await AssertRefused(HttpMethod.Put, $"{Admin}/{FirstStarter}", input, field);
    }

    [Fact]
    public async Task Save_WithATooLongTranslation_NamesTheLanguage()
    {
        var input = new { name = new { en = "Name", hi = new string('x', 81) }, description = new { en = "Text" }, parentId = (string?)null, active = true, sortOrder = 0 };

        await AssertRefused(HttpMethod.Post, Admin, input, "name.hi");
    }

    [Theory]
    [InlineData("active")]
    [InlineData("parentId")]
    [InlineData("sortOrder")]
    public async Task Update_ThatForgotAField_IsRefused(string field)
    {
        var input = JsonSerializer.SerializeToNode(Input("Name"))!.AsObject();
        input.Remove(field);

        using var response = await Send(HttpMethod.Put, $"{Admin}/{FirstStarter}", _admin, input);

        await ApiErrorTests.ReadError(response, HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Theory]
    [InlineData(Unknown)]
    [InlineData("not-an-id")]
    [InlineData("")]
    public async Task Save_UnderAParentThatDoesNotExist_IsRefused(string parentId)
    {
        await AssertRefused(HttpMethod.Post, Admin, Input("Child", parentId), "parentId");
        await AssertRefused(HttpMethod.Put, $"{Admin}/{FirstStarter}", Input("Child", parentId), "parentId");
    }

    [Fact]
    public async Task Tree_NeverGetsAThirdLevel()
    {
        var parent = await Create(Input("Parent"));
        var child = await Create(Input("Child", parent));

        await AssertRefused(HttpMethod.Post, Admin, Input("Grandchild", child), "parentId");
        await AssertRefused(HttpMethod.Put, $"{Admin}/{parent}", Input("Parent", FirstStarter), "parentId");
        await AssertRefused(HttpMethod.Put, $"{Admin}/{FirstStarter}", Input("Starter", FirstStarter), "parentId");
    }

    [Fact]
    public async Task Update_CanMoveASubcategoryAndMakeItAMainCategory()
    {
        var parent = await Create(Input("Parent"));
        var child = await Create(Input("Child", parent));

        await Update(child, Input("Child", FirstStarter));
        Assert.Equal(ObjectId.Parse(FirstStarter), (await Stored(child))["parentId"]);

        await Update(child, Input("Child"));
        Assert.Equal(BsonNull.Value, (await Stored(child))["parentId"]);
        await Delete(parent);
    }

    [Fact]
    public async Task Tree_WhenTwoCategoriesMoveUnderEachOtherAtOnce_KeepsTwoLevels()
    {
        for (var round = 0; round < 10; round++)
        {
            var one = await Create(Input("One"));
            var two = await Create(Input("Two"));

            var statuses = await AtOnce(
                Send(HttpMethod.Put, $"{Admin}/{one}", _admin, Input("One", two)),
                Send(HttpMethod.Put, $"{Admin}/{two}", _admin, Input("Two", one)));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity], statuses.Order());
        }
    }

    [Fact]
    public async Task Tree_WhenACategoryMovesWhileItGetsASubcategory_KeepsTwoLevels()
    {
        for (var round = 0; round < 10; round++)
        {
            var category = await Create(Input("Moves"));

            var statuses = await AtOnce(
                Send(HttpMethod.Put, $"{Admin}/{category}", _admin, Input("Moves", FirstStarter)),
                Send(HttpMethod.Post, Admin, _admin, Input("Child", category)));

            Assert.Contains(
                (statuses[0], statuses[1]),
                new[] { (HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity), (HttpStatusCode.UnprocessableEntity, HttpStatusCode.Created) });
        }
    }

    [Fact]
    public async Task Save_WithTheParentIdInUpperCase_CountsAsTheSameParent()
    {
        var parent = await Create(Input("Parent"));
        var child = await Create(Input("Child", parent));

        var updated = await Update(child, Input("Child", parent.ToUpperInvariant()));

        Assert.Equal(parent, updated.GetProperty("parentId").GetString());
        Assert.Single(await Audits(child));
    }

    [Fact]
    public async Task Delete_WhenUnused_RemovesItWithAnAuditRecord()
    {
        var id = await Create(Input("Unused"));

        await Delete(id);

        Assert.DoesNotContain(id, (await List(Admin, _admin)).Select(Id));
        Assert.Single(await Audits(id), entry => entry["action"] == "CATEGORY_DELETED");
    }

    [Fact]
    public async Task Delete_WhenADoctorHasIt_IsRefused_ButItCanBeMadeInactive()
    {
        var id = await Create(Input("Used"));
        await _database.GetCollection<BsonDocument>("doctors")
            .InsertOneAsync(
                new BsonDocument
                {
                    ["categoryId"] = ObjectId.Parse(id),
                    ["slug"] = "dr-sen",
                    ["registrationNumber"] = "1",
                    ["registrationCouncil"] = "WBMC",
                    ["registrationKey"] = "WBMC:1",
                },
                cancellationToken: Cancel);

        using var response = await Send(HttpMethod.Delete, $"{Admin}/{id}", _admin);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "IN_USE");
        await Update(id, Input("Used", active: false));
        Assert.False((await Stored(id))["active"].AsBoolean);
        Assert.DoesNotContain(await Audits(id), entry => entry["action"] == "CATEGORY_DELETED");
    }

    [Fact]
    public async Task Delete_WhenItHasASubcategory_IsRefused()
    {
        var parent = await Create(Input("Parent"));
        await Create(Input("Child", parent, active: false));

        using var response = await Send(HttpMethod.Delete, $"{Admin}/{parent}", _admin);

        await ApiErrorTests.ReadError(response, HttpStatusCode.Conflict, "IN_USE");
        await Stored(parent);
    }

    [Fact]
    public async Task Delete_WhileASubcategoryIsAdded_NeverLeavesItWithoutAParent()
    {
        for (var round = 0; round < 10; round++)
        {
            var parent = await Create(Input("Parent"));

            var statuses = await AtOnce(
                Send(HttpMethod.Delete, $"{Admin}/{parent}", _admin),
                Send(HttpMethod.Post, Admin, _admin, Input("Child", parent)));

            Assert.Contains(
                (statuses[0], statuses[1]),
                new[] { (HttpStatusCode.NoContent, HttpStatusCode.UnprocessableEntity), (HttpStatusCode.Conflict, HttpStatusCode.Created) });
        }
    }

    [Theory]
    [InlineData(Unknown)]
    [InlineData("not-an-id")]
    public async Task UnknownCategory_Is404(string id)
    {
        using var update = await Send(HttpMethod.Put, $"{Admin}/{id}", _admin, Input("Name"));
        using var delete = await Send(HttpMethod.Delete, $"{Admin}/{id}", _admin);

        await ApiErrorTests.ReadError(update, HttpStatusCode.NotFound, "NOT_FOUND");
        await ApiErrorTests.ReadError(delete, HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task AdminEndpoints_LetInOnlyAdminsWithThePermission()
    {
        (string? Token, HttpStatusCode Status, string Code)[] refused =
        [
            (null, HttpStatusCode.Unauthorized, "UNAUTHENTICATED"),
            (Token(UserRole.Patient), HttpStatusCode.Forbidden, "FORBIDDEN"),
            (Token(UserRole.Doctor), HttpStatusCode.Forbidden, "FORBIDDEN"),
            (Token(UserRole.ClinicAdmin), HttpStatusCode.Forbidden, "FORBIDDEN"),
            (Token(UserRole.Admin, AdminPermissions.Approve), HttpStatusCode.Forbidden, "FORBIDDEN"),
        ];

        foreach (var (token, status, code) in refused)
        {
            using var list = await Send(HttpMethod.Get, Admin, token);
            using var create = await Send(HttpMethod.Post, Admin, token, Input("Name"));
            using var update = await Send(HttpMethod.Put, $"{Admin}/{FirstStarter}", token, Input("Name"));
            using var delete = await Send(HttpMethod.Delete, $"{Admin}/{FirstStarter}", token);
            foreach (var response in new[] { list, create, update, delete })
            {
                await ApiErrorTests.ReadError(response, status, code);
            }
        }

        Assert.Equal(10, (await List(Admin, Token(UserRole.RootAdmin))).Count);
        Assert.Equal("General Physician", (await Stored(FirstStarter))["name"]["en"]);
    }

    private static object Input(string name, string? parentId = null, bool active = true, int sortOrder = 1000) =>
        new { name = new { en = name }, description = new { en = "Text" }, parentId, active, sortOrder };

    private static string Id(JsonElement category) => category.GetProperty("id").GetString()!;

    private static async Task<HttpStatusCode[]> AtOnce(params Task<HttpResponseMessage>[] requests)
    {
        var responses = await Task.WhenAll(requests);
        var statuses = responses.Select(response => response.StatusCode).ToArray();
        Array.ForEach(responses, response => response.Dispose());
        return statuses;
    }

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, string? token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, new Uri($"/api/v1{path}", UriKind.Relative));
        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        request.Content = body is null ? null : JsonContent.Create(body);
        return await _client.SendAsync(request, Cancel);
    }

    private async Task<List<JsonElement>> List(string path, string? token)
    {
        using var response = await Send(HttpMethod.Get, path, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [.. (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).EnumerateArray()];
    }

    private async Task<string> Create(object input)
    {
        using var response = await Send(HttpMethod.Post, Admin, _admin, input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Id(await response.Content.ReadFromJsonAsync<JsonElement>(Cancel));
    }

    private async Task<JsonElement> Update(string id, object input)
    {
        using var response = await Send(HttpMethod.Put, $"{Admin}/{id}", _admin, input);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private async Task Delete(string id)
    {
        using var response = await Send(HttpMethod.Delete, $"{Admin}/{id}", _admin);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task AssertRefused(HttpMethod method, string path, object input, string field)
    {
        using var response = await Send(method, path, _admin, input);
        var error = await ApiErrorTests.ReadError(response, HttpStatusCode.UnprocessableEntity, "VALIDATION_FAILED");
        Assert.Equal([field], error.GetProperty("fields").EnumerateObject().Select(property => property.Name));
    }

    private Task<BsonDocument> Stored(string id) =>
        _database.GetCollection<BsonDocument>("categories").Find(category => category["_id"] == ObjectId.Parse(id)).SingleAsync(Cancel);

    private Task<List<BsonDocument>> Audits(string id) =>
        _database.GetCollection<BsonDocument>("auditLogs").Find(entry => entry["entityId"] == ObjectId.Parse(id)).ToListAsync(Cancel);

    private string Token(UserRole role, params string[] permissions) =>
        _api.Services.GetRequiredService<IAccessTokens>().Issue(AdminId, role, new StaffScope(null, null, permissions)).Token;
}
