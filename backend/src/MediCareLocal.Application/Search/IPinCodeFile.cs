using MediCareLocal.Application.Results;
using MediCareLocal.Domain.Search;

namespace MediCareLocal.Application.Search;

/// <summary>The India Post directory on disk, and the report that has the same columns.</summary>
public interface IPinCodeFile
{
    Result<PinCodeFileContent> Read(string path);

    /// <summary>Writes one line for each area, with an empty latitude and longitude to fill in.</summary>
    Task<Result> WriteReportAsync(string path, IEnumerable<PinArea> areas, CancellationToken cancellationToken);
}

/// <param name="Areas">The usable lines, in the order of the file. An area can be there twice.</param>
/// <param name="SkippedLines">Line numbers without a valid PIN code, or without a name.</param>
public sealed record PinCodeFileContent(IReadOnlyList<PinArea> Areas, IReadOnlyList<long> SkippedLines);
