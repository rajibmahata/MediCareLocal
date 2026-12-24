using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;

namespace MediCareLocal.Application.Bookings;

/// <summary>
/// The link in a message to a patient. It says which booking to open and lets nobody in: the patient logs in with
/// an OTP first. The signature stops people from trying ids.
/// </summary>
public sealed class BookingLink(ISecrets secrets, IAppInfo app)
{
    private const char Separator = '.';
    private const string Purpose = "booking.link";

    /// <summary>The token comes after <c>#</c>, which a browser never sends, so no access log has it.</summary>
    internal string AddressOf(string bookingId) =>
        $"{app.PublicUrl}/bookings#token={bookingId}{Separator}{secrets.Hash(Purpose, bookingId)}";

    /// <summary>The id of the booking, or nothing when the token was not made by this server.</summary>
    internal string? Read(string token)
    {
        var parts = token.Split(Separator);
        return parts.Length == 2 && secrets.HashMatches(Purpose, parts[0], parts[1]) ? parts[0] : null;
    }
}

/// <summary>Opens the booking of a link, for the patient who is logged in.</summary>
public sealed class OpenBookingLinkHandler(BookingLink link, IBookingRepository bookings)
{
    private static readonly Error BadLink = new(ErrorCode.LinkInvalid, "The link is not complete.");

    public async Task<Result<BookingView>> HandleAsync(string token, CancellationToken cancellationToken)
    {
        if (link.Read(token) is not { } bookingId)
        {
            return BadLink;
        }

        return await bookings.ReadAsync(bookingId, cancellationToken) is { } booking ? booking : BookingErrors.NotFound;
    }
}
