using MediCareLocal.Application.Search;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure;
using MediCareLocal.Infrastructure.Logging;

namespace MediCareLocal.Worker;

/// <summary>
/// <c>import-pin-codes &lt;file&gt;</c> imports the India Post directory and stops. The PIN codes
/// without a location are in a new file beside it, <c>&lt;file&gt;.without-location.csv</c>.
/// </summary>
internal sealed partial class ImportPinCodesCommand(ImportPinCodesHandler handler, ILogger<ImportPinCodesCommand> logger)
{
    public const string Name = "import-pin-codes";

    private const int LinesInLog = 20;

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 2)
        {
            await Console.Error.WriteLineAsync($"Usage: {Name} <file.csv>");
            return 1;
        }

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddJsonLogging();
        builder.Services.AddScoped<ICaller, WorkerCaller>();
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddScoped<ImportPinCodesHandler>();
        builder.Services.AddScoped<ImportPinCodesCommand>();

        // Starting runs the migrations, so the unique index exists before the first write.
        using var host = builder.Build();
        await host.StartAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        var succeeded = await scope.ServiceProvider.GetRequiredService<ImportPinCodesCommand>().ImportAsync(args[1], stopping);
        await host.StopAsync(CancellationToken.None);
        return succeeded ? 0 : 1;
    }

    private async Task<bool> ImportAsync(string file, CancellationToken cancellationToken)
    {
        var report = $"{file}.without-location.csv";
        var result = await handler.HandleAsync(new ImportPinCodes(file, report), cancellationToken);
        if (!result.IsSuccess)
        {
            LogRefused(result.Error.Message);
            return false;
        }

        var import = result.Value;
        LogImported(import.Added, import.Updated, import.Unchanged);
        LogWithoutLocation(import.PinCodesWithoutLocation, report);
        if (import.SkippedLines.Count > 0)
        {
            LogSkipped(import.SkippedLines.Count, string.Join(", ", import.SkippedLines.Take(LinesInLog)));
        }

        return true;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Areas: {Added} added, {Updated} updated, {Unchanged} unchanged")]
    private partial void LogImported(int added, int updated, int unchanged);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Count} PIN codes have no location. They are in {Report}")]
    private partial void LogWithoutLocation(int count, string report);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Count} lines have no valid PIN code or no name, and were skipped. The first are {Lines}")]
    private partial void LogSkipped(int count, string lines);

    [LoggerMessage(Level = LogLevel.Error, Message = "The import stopped. {Reason}")]
    private partial void LogRefused(string reason);
}
