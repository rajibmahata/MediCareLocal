using System.Globalization;
using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Admin;

/// <param name="Waiting">Who waits.</param>
/// <param name="IsOverdue">Longer than the 48 hours that we promise.</param>
/// <param name="Blockers">The errors that an approval would give now.</param>
public sealed record QueueItem(WaitingApproval Waiting, bool IsOverdue, IReadOnlyList<ErrorCode> Blockers);

/// <param name="Items">The longest wait first.</param>
/// <param name="NextCursor">Empty on the last page.</param>
public sealed record QueuePage(IReadOnlyList<QueueItem> Items, string? NextCursor);

/// <summary>Shows the admins which clinics and doctors wait for a decision.</summary>
public sealed class ReadApprovalQueueHandler(IWaitingApprovals approvals, TimeProvider time)
{
    public static readonly TimeSpan Target = TimeSpan.FromHours(48);

    private static readonly long LastMoment = DateTimeOffset.MaxValue.ToUnixTimeMilliseconds();

    private static readonly Error WrongCursor = new(ErrorCode.ValidationFailed, "One or more fields are not valid.")
    {
        Fields = new Dictionary<string, string> { ["cursor"] = "From the page before." },
    };

    public async Task<Result<QueuePage>> HandleAsync(string? cursor, int limit, CancellationToken cancellationToken)
    {
        QueuePosition? after = null;
        if (!string.IsNullOrEmpty(cursor) && (after = ReadCursor(cursor)) is null)
        {
            return WrongCursor;
        }

        // One more than asked for tells if there is another page.
        var found = await approvals.ReadAsync(after, limit + 1, cancellationToken);
        var now = time.GetUtcNow().UtcDateTime;
        var items = found.Take(limit)
            .Select(waiting => new QueueItem(waiting, now - waiting.SubmittedAt > Target, [.. BlockersOf(waiting)]))
            .ToList();
        return new QueuePage(items, found.Count > limit ? WriteCursor(items[^1].Waiting) : null);
    }

    private static IEnumerable<ErrorCode> BlockersOf(WaitingApproval waiting)
    {
        if (!waiting.IsConfirmed)
        {
            yield return waiting.Type == ApprovalType.Clinic ? ErrorCode.OwnerNotConfirmed : ErrorCode.DoctorNotConfirmed;
        }

        if (waiting is { Type: ApprovalType.Doctor, HasCertificate: false })
        {
            yield return ErrorCode.CertificateMissing;
        }
    }

    private static string WriteCursor(WaitingApproval last) =>
        string.Create(CultureInfo.InvariantCulture, $"{new DateTimeOffset(last.SubmittedAt).ToUnixTimeMilliseconds()}-{last.Id}");

    private static QueuePosition? ReadCursor(string cursor) =>
        cursor.Split('-') is [var at, { Length: 24 } id]
        && long.TryParse(at, NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds)
        && milliseconds <= LastMoment
        && id.All(char.IsAsciiHexDigitLower)
            ? new QueuePosition(DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime, id)
            : null;
}
