using FluentValidation;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Search;

namespace MediCareLocal.Application.Search;

/// <summary>Imports the India Post directory and reports the PIN codes that have no location.</summary>
public sealed record ImportPinCodes(string File, string Report);

public sealed record PinCodeImport(
    int Added, int Updated, int Unchanged, IReadOnlyList<long> SkippedLines, int PinCodesWithoutLocation);

public sealed class ImportPinCodesValidator : AbstractValidator<ImportPinCodes>
{
    public ImportPinCodesValidator()
    {
        RuleFor(command => command.File).NotEmpty();
        RuleFor(command => command.Report).NotEmpty().NotEqual(command => command.File);
    }
}

/// <summary>
/// Safe to run again: only areas that are new or different are written. Nothing is deleted, and a
/// line without a location never removes a location that is already stored.
/// </summary>
public sealed class ImportPinCodesHandler(IPinCodeFile file, IPinCodeRepository pinCodes, IUnitOfWork unitOfWork)
{
    // The first three digits are a sorting district of India Post, with a few hundred areas. The
    // whole directory is too big for one transaction.
    private const int RegionDigits = 3;

    public async Task<Result<PinCodeImport>> HandleAsync(ImportPinCodes command, CancellationToken cancellationToken)
    {
        var validation = await new ImportPinCodesValidator().ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var content = file.Read(command.File);
        if (!content.IsSuccess)
        {
            return content.Error;
        }

        int added = 0, updated = 0, unchanged = 0;
        var withoutLocation = new List<PinArea>();
        var regions = content.Value.Areas
            .GroupBy(area => area.Key.PinCode[..RegionDigits])
            .OrderBy(region => region.Key, StringComparer.Ordinal);
        foreach (var region in regions)
        {
            var incoming = Merge(region);
            var result = await unitOfWork.RunAsync(
                (transaction, cancel) => ImportRegionAsync(region.Key, incoming, transaction, cancel), cancellationToken);
            if (!result.IsSuccess)
            {
                return result.Error;
            }

            added += result.Value.Added;
            updated += result.Value.Updated;
            unchanged += result.Value.Unchanged;
            withoutLocation.AddRange(result.Value.WithoutLocation);
        }

        var report = await file.WriteReportAsync(command.Report, withoutLocation, cancellationToken);
        if (!report.IsSuccess)
        {
            return report.Error;
        }

        return new PinCodeImport(added, updated, unchanged, content.Value.SkippedLines, withoutLocation.Count);
    }

    private async Task<Result<Region>> ImportRegionAsync(
        string digits, List<PinArea> incoming, ITransaction transaction, CancellationToken cancellationToken)
    {
        var areas = (await pinCodes.StartingWithAsync(digits, cancellationToken)).ToDictionary(area => area.Key);
        var added = 0;
        var changed = new List<PinArea>();
        foreach (var area in incoming)
        {
            var known = areas.GetValueOrDefault(area.Key);
            var next = area with { Location = area.Location ?? known?.Location };
            if (next == known)
            {
                continue;
            }

            added += known is null ? 1 : 0;
            changed.Add(next);
            areas[next.Key] = next;
        }

        if (changed.Count > 0)
        {
            await pinCodes.SaveAsync(changed, cancellationToken);
            transaction.Audit(new AuditEntry(
                "PIN_CODES_IMPORTED", "pinCode", $"pinCodes:{digits}", "pinCode", "area", "district", "state", "location"));
        }

        // One line for each PIN code, which is all that a person has to fill in.
        var inFile = incoming.Select(area => area.Key.PinCode).ToHashSet();
        var withoutLocation = areas.Values
            .Where(area => inFile.Contains(area.Key.PinCode))
            .GroupBy(area => area.Key.PinCode)
            .Where(pinCode => pinCode.All(area => area.Location is null))
            .Select(pinCode => pinCode.MinBy(area => area.Key.Area, StringComparer.Ordinal)!)
            .OrderBy(area => area.Key.PinCode, StringComparer.Ordinal)
            .ToList();
        return new Region(added, changed.Count - added, incoming.Count - changed.Count, withoutLocation);
    }

    // A branch office and a sub office can have one name. The first location wins.
    private static List<PinArea> Merge(IEnumerable<PinArea> areas) =>
        [.. areas.GroupBy(area => area.Key).Select(same => same.FirstOrDefault(area => area.Location is not null) ?? same.First())];

    private sealed record Region(int Added, int Updated, int Unchanged, IReadOnlyList<PinArea> WithoutLocation);
}
