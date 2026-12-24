using MediCareLocal.Application.Results;
using MediCareLocal.Application.Search;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure.Mongo.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.IntegrationTests;

/// <summary>QA-DATA-01, with invented post offices in the format of the India Post directory.</summary>
public sealed class PinCodeImportTests(SharedDependencies shared) : IAsyncLifetime
{
    private const string Header =
        "circlename,regionname,divisionname,officename,pincode,officetype,delivery,district,statename,latitude,longitude";

    private readonly TestDatabase _database = new(shared);
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("pin-codes-");

    private string Report => Path.Combine(_folder.FullName, "report.csv");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var scope = _database.NewScope();
        await scope.ServiceProvider.GetServices<IHostedService>().OfType<MigrationRunner>().Single().StartAsync(Cancel);
        await _database.Collection("auditLogs").DeleteManyAsync(FilterDefinition<BsonDocument>.Empty, Cancel);
    }

    public async ValueTask DisposeAsync()
    {
        _folder.Delete(recursive: true);
        await _database.DisposeAsync();
    }

    [Fact]
    public async Task Import_StoresTheAreaWithLongitudeFirst()
    {
        await Import(Line("North Example S.O", "700001", "22.57", "88.35"));

        var area = Assert.Single(await _database.All("pinCodes"));
        Assert.Equal("700001", area["pinCode"]);
        Assert.Equal("North Example", area["area"]);
        Assert.Equal("Example District", area["district"]);
        Assert.Equal("West Bengal", area["state"]);
        Assert.Equal(new BsonDocument { ["type"] = "Point", ["coordinates"] = new BsonArray { 88.35, 22.57 } }, area["location"]);
        Assert.Equal(1, area["schemaVersion"]);
        Assert.True(area["createdAt"].IsValidDateTime && area["updatedAt"].IsValidDateTime);
    }

    [Fact]
    public async Task Import_RunTwice_AddsNoDuplicatesAndWritesNothing()
    {
        string[] lines =
        [
            Line("North Example S.O", "700001", "22.57", "88.35"),
            Line("South Example B.O", "700001", "NA", "NA"),
            Line("Far Example B.O", "560001", "NA", "NA"),
        ];
        var first = await Import(lines);
        var stored = await _database.All("pinCodes");
        var audited = await _database.All("auditLogs");

        var second = await Import(lines);

        Assert.Equal((3, 0, 0), (first.Added, first.Updated, first.Unchanged));
        Assert.Equal((0, 0, 3), (second.Added, second.Updated, second.Unchanged));
        Assert.Equal(stored, await _database.All("pinCodes"));
        Assert.Equal(["pinCodes:560", "pinCodes:700"], audited.Select(entry => entry["entityId"].AsString));
        Assert.Equal(audited.Count, (await _database.All("auditLogs")).Count);
    }

    [Fact]
    public async Task Import_ReportsEachPinCodeWithoutALocationOnce()
    {
        var import = await Import(
            Line("Located S.O", "700001", "22.57", "88.35"),
            Line("Unlocated B.O", "700001", "NA", "NA"),
            Line("Second B.O", "700002", "", ""),
            Line("\"First, Old B.O\"", "700002", "NA", "NA"),
            Line("Swapped B.O", "700003", "88.35", "22.57"),
            Line("Text B.O", "700004", "22°34'N", "88°21'E"));

        Assert.Equal(3, import.PinCodesWithoutLocation);
        Assert.Equal(
            [
                "pincode,officename,district,statename,latitude,longitude",
                "700002,\"First, Old\",\"Example District\",\"West Bengal\",,",
                "700003,\"Swapped\",\"Example District\",\"West Bengal\",,",
                "700004,\"Text\",\"Example District\",\"West Bengal\",,",
            ],
            await File.ReadAllLinesAsync(Report, Cancel));
    }

    [Fact]
    public async Task Import_OfTheReportWithLocationsFilledIn_KeepsThemWhenTheDirectoryRunsAgain()
    {
        var line = Line("North Example B.O", "700001", "NA", "NA");
        await Import(line);
        var filledIn = (await File.ReadAllLinesAsync(Report, Cancel))[1].Replace(",,", ",22.57,88.35", StringComparison.Ordinal);

        var fixes = await ImportFile("pincode,officename,district,statename,latitude,longitude", filledIn);
        var again = await Import(line);

        Assert.Equal((0, 1, 0), (fixes.Added, fixes.Updated, fixes.PinCodesWithoutLocation));
        Assert.Equal((0, 0, 1), (again.Added, again.Updated, again.Unchanged));
        Assert.Equal(0, again.PinCodesWithoutLocation);
        Assert.False(Assert.Single(await _database.All("pinCodes"))["location"].IsBsonNull);
    }

    [Fact]
    public async Task Import_WhenOneAreaIsListedTwice_StoresItOnceWithItsLocation()
    {
        await Import(Line("North Example B.O", "700001", "NA", "NA"), Line("North Example S.O", "700001", "22.57", "88.35"));

        Assert.False(Assert.Single(await _database.All("pinCodes"))["location"].IsBsonNull);
    }

    [Fact]
    public async Task Import_SkipsABadLineAndSaysWhichOne()
    {
        var import = await Import(Line("Bad B.O", "12", "NA", "NA"), Line("Good B.O", "700001", "22.57", "88.35"));

        Assert.Equal([2L], import.SkippedLines);
        Assert.Equal(1, import.Added);
    }

    [Fact]
    public async Task Import_OfAnotherFile_IsRefusedAndNamesTheMissingColumns()
    {
        var result = await Run("officename,pincode", "Example,700001");

        Assert.Equal(ErrorCode.ValidationFailed, result.Error!.Code);
        Assert.Contains("district, statename, latitude, longitude", result.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Import_OfAMissingFile_IsRefused()
    {
        await using var scope = _database.NewScope();

        var result = await Handler(scope).HandleAsync(new ImportPinCodes(Path.Combine(_folder.FullName, "none.csv"), Report), Cancel);

        Assert.Equal(ErrorCode.ValidationFailed, result.Error!.Code);
    }

    [Fact]
    public async Task Import_OfABrokenLine_IsRefusedAndNamesTheLine()
    {
        var result = await Run(Header, Line("Good B.O", "700001", "22.57", "88.35"), Line("\"Bad\" B.O", "700002", "NA", "NA"));

        Assert.StartsWith("Line 3 ", result.Error!.Message, StringComparison.Ordinal);
        Assert.Empty(await _database.All("pinCodes"));
    }

    [Fact]
    public async Task Import_WhenTheReportCannotBeSaved_SaysSo()
    {
        Directory.CreateDirectory(Report);

        var result = await Run(Header, Line("Good B.O", "700001", "22.57", "88.35"));

        Assert.Contains("report could not be saved", result.Error!.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Migrations_CreateTheIndexesOfPinCodes()
    {
        using var cursor = await _database.Collection("pinCodes").Indexes.ListAsync(Cancel);
        var indexes = await cursor.ToListAsync(Cancel);

        Assert.True(indexes.Single(index => index["name"] == "pinCode_1_area_1_district_1")["unique"].AsBoolean);
        Assert.Contains(indexes, index => index["name"] == "area_text_district_text");
    }

    private static string Line(string office, string pinCode, string latitude, string longitude) =>
        $"Example Circle,Example Region,Example Division,{office},{pinCode},BO,Delivery,EXAMPLE DISTRICT,WEST BENGAL,{latitude},{longitude}";

    private Task<PinCodeImport> Import(params string[] lines) => ImportFile(Header, lines);

    private async Task<PinCodeImport> ImportFile(string header, params string[] lines)
    {
        var result = await Run(header, lines);
        Assert.Null(result.Error);
        return result.Value;
    }

    private async Task<Result<PinCodeImport>> Run(string header, params string[] lines)
    {
        var file = Path.Combine(_folder.FullName, "directory.csv");
        await File.WriteAllLinesAsync(file, lines.Prepend(header), Cancel);
        await using var scope = _database.NewScope();
        return await Handler(scope).HandleAsync(new ImportPinCodes(file, Report), Cancel);
    }

    private static ImportPinCodesHandler Handler(AsyncServiceScope scope) => new(
        scope.ServiceProvider.GetRequiredService<IPinCodeFile>(),
        scope.ServiceProvider.GetRequiredService<IPinCodeRepository>(),
        scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
}
