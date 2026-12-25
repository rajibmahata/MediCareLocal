using MediCareLocal.Application.Search;
using MediCareLocal.Domain.Search;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Search;

internal sealed class AreaDirectory(IMongoDatabase database) : IAreaDirectory
{
    // Far more than the PIN codes of one request have.
    private const int MostAreasOfPinCodes = 2000;

    // Unicode sorts this sign after every other one.
    private const string AfterEverySign = "\uffff";

    /// <summary>Capitals and accents do not matter. The index on the names has the same one, or it would not be used.</summary>
    internal static readonly Collation NameOrder = new("en", strength: CollationStrength.Primary);

    private static readonly FilterDefinitionBuilder<PinCodeDocument> Filter = Builders<PinCodeDocument>.Filter;

    private readonly IMongoCollection<PinCodeDocument> _areas =
        database.GetCollection<PinCodeDocument>(PinCodeDocument.Collection);

    public Task<IReadOnlyList<PinArea>> OfPinCodesAsync(IReadOnlyCollection<string> pinCodes, CancellationToken cancellationToken) =>
        ReadAsync(ByPinCode(_areas.Find(Filter.In(area => area.PinCode, pinCodes))), MostAreasOfPinCodes, cancellationToken);

    public Task<IReadOnlyList<PinArea>> StartingWithDigitsAsync(string digits, int most, CancellationToken cancellationToken) =>
        ReadAsync(ByPinCode(_areas.Find(Filter.Where(area => area.PinCode.StartsWith(digits)))), most, cancellationToken);

    public Task<IReadOnlyList<PinArea>> NamedAsync(string name, int most, CancellationToken cancellationToken) =>
        ReadAsync(ByName(Filter.Eq(area => area.Area, name)), most, cancellationToken);

    public Task<IReadOnlyList<PinArea>> StartingWithNameAsync(string text, int most, CancellationToken cancellationToken) =>
        ReadAsync(
            ByName(Filter.And(Filter.Gte(area => area.Area, text), Filter.Lt(area => area.Area, text + AfterEverySign))),
            most,
            cancellationToken);

    public Task<IReadOnlyList<PinArea>> WithWordsAsync(IReadOnlyCollection<string> words, int most, CancellationToken cancellationToken) =>
        ReadAsync(
            _areas.Find(Filter.Text(string.Join(' ', words.Select(word => $"\"{word}\""))), new FindOptions { MaxTime = ClinicSearch.LongestQuery })
                .Sort(Builders<PinCodeDocument>.Sort.MetaTextScore("score").Ascending(area => area.PinCode)),
            most,
            cancellationToken);

    private static IFindFluent<PinCodeDocument, PinCodeDocument> ByPinCode(IFindFluent<PinCodeDocument, PinCodeDocument> areas) =>
        areas.SortBy(area => area.PinCode).ThenBy(area => area.Area);

    private IFindFluent<PinCodeDocument, PinCodeDocument> ByName(FilterDefinition<PinCodeDocument> filter) =>
        _areas.Find(filter, new FindOptions { Collation = NameOrder }).SortBy(area => area.Area).ThenBy(area => area.PinCode);

    private static async Task<IReadOnlyList<PinArea>> ReadAsync(
        IFindFluent<PinCodeDocument, PinCodeDocument> areas, int most, CancellationToken cancellationToken)
    {
        var found = await areas
            .Project(area => new { area.PinCode, area.Area, area.District, area.State, area.Location })
            .Limit(most)
            .ToListAsync(cancellationToken);
        return [.. found.Select(area => PinCodeRepository.ToArea(area.PinCode, area.Area, area.District, area.State, area.Location))];
    }
}
