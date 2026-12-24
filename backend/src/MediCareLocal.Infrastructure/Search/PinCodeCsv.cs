using System.Globalization;
using System.Text;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Search;
using MediCareLocal.Domain.Search;
using Microsoft.VisualBasic.FileIO;

namespace MediCareLocal.Infrastructure.Search;

/// <summary>The CSV file of the All India Pincode Directory on data.gov.in. The order of the columns does not matter.</summary>
internal sealed class PinCodeCsv : IPinCodeFile
{
    private static readonly string[] Columns = ["pincode", "officename", "district", "statename", "latitude", "longitude"];

    public Result<PinCodeFileContent> Read(string path)
    {
        if (!File.Exists(path))
        {
            return Invalid("The file does not exist.");
        }

        try
        {
            using var parser = new TextFieldParser(path, Encoding.UTF8) { HasFieldsEnclosedInQuotes = true };
            parser.SetDelimiters(",");
            return Read(parser);
        }
        catch (MalformedLineException e)
        {
            return Invalid($"Line {e.LineNumber} is not valid CSV. Nothing was imported.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Invalid("The file cannot be read. Nothing was imported.");
        }
    }

    public async Task<Result> WriteReportAsync(string path, IEnumerable<PinArea> areas, CancellationToken cancellationToken)
    {
        var lines = areas.Select(area =>
            string.Join(',', area.Key.PinCode, Quote(area.Key.Area), Quote(area.Key.District), Quote(area.State), "", ""));

        // With a byte order mark, so that a spreadsheet program reads the names correctly.
        try
        {
            await File.WriteAllLinesAsync(path, lines.Prepend(string.Join(',', Columns)), new UTF8Encoding(true), cancellationToken);
            return Result.Success();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Invalid("The PIN codes were imported, but the report could not be saved. Make the folder writable and run it again.");
        }
    }

    private static Result<PinCodeFileContent> Read(TextFieldParser parser)
    {
        var header = (parser.ReadFields() ?? []).Select(name => name.Trim().ToLowerInvariant()).ToList();
        var positions = Columns.Select(column => header.IndexOf(column)).ToArray();
        var missing = Columns.Where((_, i) => positions[i] < 0).ToArray();
        if (missing.Length > 0)
        {
            return Invalid($"The first line has no column {string.Join(", ", missing)}.");
        }

        var areas = new List<PinArea>();
        var skipped = new List<long>();
        while (!parser.EndOfData)
        {
            var line = parser.LineNumber;
            var fields = parser.ReadFields()!;
            var values = positions.Select(position => position < fields.Length ? fields[position] : "").ToArray();
            if (PinArea.FromPostOffice(values[0], values[1], values[2], values[3], ToLocation(values[4], values[5])) is { } area)
            {
                areas.Add(area);
            }
            else
            {
                skipped.Add(line);
            }
        }

        return new PinCodeFileContent(areas, skipped);
    }

    // The directory has NA, empty fields and text such as 22°34'N. Those count as no location.
    private static Location? ToLocation(string latitude, string longitude) =>
        TryParse(latitude, out var north) && TryParse(longitude, out var east) ? Location.InIndia(north, east) : null;

    private static bool TryParse(string text, out double degrees) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out degrees);

    private static string Quote(string text) => $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private static Error Invalid(string message) => new(ErrorCode.ValidationFailed, message);
}
