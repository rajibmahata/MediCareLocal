using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Bookings;

/// <summary>
/// Stops one phone from booking and cancelling again and again, because each time sends paid messages to the
/// clinic. It counts new bookings, so a patient can always cancel. It counts for the phone and not for the
/// account, so closing the account and opening a new one does not help. Needs a unit of work, and a booking only
/// counts when that is saved.
/// </summary>
public sealed class BookingLimit(IOtpRepository sendLimits, ISecrets secrets, TimeProvider time)
{
    private const int MostInWindow = 10;
    private const string Purpose = "booking.phone";
    private static readonly TimeSpan Window = TimeSpan.FromHours(24);

    /// <returns>RATE_LIMITED when this phone made too many bookings, and otherwise nothing.</returns>
    internal async Task<Error?> CountAsync(string phone, CancellationToken cancellationToken)
    {
        var limit = await sendLimits.GetSendLimitAsync(secrets.Hash(Purpose, phone), MostInWindow, Window, cancellationToken);
        if (!limit.TrySend(time.GetUtcNow().UtcDateTime, out var wait))
        {
            return new Error(ErrorCode.RateLimited, "Too many new bookings with this phone.") { RetryAfter = wait };
        }

        await sendLimits.SaveSendLimitAsync(limit, cancellationToken);
        return null;
    }
}
