using MediCareLocal.Domain.Search;

namespace MediCareLocal.Application.Search;

/// <summary>Reads the PIN code directory for the public. The import uses <see cref="IPinCodeRepository"/>.</summary>
public interface IAreaDirectory
{
    /// <summary>The areas of these PIN codes.</summary>
    Task<IReadOnlyList<PinArea>> OfPinCodesAsync(IReadOnlyCollection<string> pinCodes, CancellationToken cancellationToken);

    /// <summary>Areas whose PIN code starts with these digits, by PIN code and name.</summary>
    Task<IReadOnlyList<PinArea>> StartingWithDigitsAsync(string digits, int most, CancellationToken cancellationToken);

    /// <summary>Areas with exactly this name. Capitals and accents do not matter.</summary>
    Task<IReadOnlyList<PinArea>> NamedAsync(string name, int most, CancellationToken cancellationToken);

    /// <summary>Areas whose name starts with this text, by name. Capitals and accents do not matter.</summary>
    Task<IReadOnlyList<PinArea>> StartingWithNameAsync(string text, int most, CancellationToken cancellationToken);

    /// <summary>Areas that have all these words in their name or district, at least one of them as a whole word. The best ones first.</summary>
    Task<IReadOnlyList<PinArea>> WithWordsAsync(IReadOnlyCollection<string> words, int most, CancellationToken cancellationToken);
}
