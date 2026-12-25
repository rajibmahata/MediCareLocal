using System.Text.Json.Serialization;
using MediCareLocal.Api.Clinics;
using MediCareLocal.Api.Http;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.Api.Bookings;

/// <summary>A field that is not here is refused, so that no note about health gets in.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConfirmBookingRequest(
    string SlotId,
    string HoldToken,
    [property: JsonRequired][property: JsonConverter(typeof(UpperSnakeCaseEnum<BookingFor>))] BookingFor BookingFor)
{
    internal ConfirmBooking ToCommand(Guid idempotencyKey) => new(SlotId, HoldToken, BookingFor, idempotencyKey);
}

/// <summary>A field that is not here is refused, as in <see cref="ConfirmBookingRequest"/>.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RescheduleBookingRequest(string SlotId, string HoldToken)
{
    internal RescheduleBooking ToCommand(string bookingId, Guid idempotencyKey) => new(bookingId, SlotId, HoldToken, idempotencyKey);
}

public sealed record BookingResponse(
    string Id,
    int SerialNumber,
    [property: JsonConverter(typeof(UpperSnakeCaseEnum<BookingStatus>))] BookingStatus Status,
    DateTime StartAt,
    DateOnly ServiceDate,
    string DoctorName,
    string ClinicName,
    AddressModel ClinicAddress,
    [property: JsonConverter(typeof(UpperSnakeCaseEnum<BookingFor>))] BookingFor BookingFor,

    // Reviews come with REV-01.
    bool CanReview = false)
{
    internal static BookingResponse From(BookingView view) => new(
        view.Booking.Id,
        view.Booking.SerialNumber,
        view.Booking.Status,
        view.Booking.Slot.StartAt,
        view.Booking.Slot.ServiceDate,
        view.DoctorName,
        view.ClinicName,
        AddressModel.From(view.ClinicAddress),
        view.Booking.BookingFor);
}

public sealed record BookingPageResponse(BookingResponse[] Items, string? NextCursor)
{
    internal static BookingPageResponse From(BookingPage page) => new([.. page.Items.Select(BookingResponse.From)], page.NextCursor);
}
