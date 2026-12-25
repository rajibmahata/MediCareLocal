using System.Text.Json.Serialization;
using MediCareLocal.Api.Http;
using MediCareLocal.Application.Bookings;
using MediCareLocal.Domain.Bookings;

namespace MediCareLocal.Api.Bookings;

/// <summary>What the front desk can set. The other statuses have their own endpoints.</summary>
public enum QueueStatus
{
    Waiting,
    InProgress,
    Done,
    NoShow,
}

/// <summary>A field that is not here is refused, so that no note about health gets in.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ChangeBookingStatusRequest(
    [property: JsonRequired][property: JsonConverter(typeof(UpperSnakeCaseEnum<QueueStatus>))] QueueStatus Status,
    bool Undo = false)
{
    internal ChangeBookingStatus ToCommand(string bookingId) => new(
        bookingId,
        Status switch
        {
            QueueStatus.Waiting => BookingStatus.Waiting,
            QueueStatus.InProgress => BookingStatus.InProgress,
            QueueStatus.Done => BookingStatus.Done,
            QueueStatus.NoShow => BookingStatus.NoShow,
            _ => throw new InvalidOperationException("This status is not known."),
        },
        Undo);
}

public sealed record QueueItemResponse(
    string BookingId,
    int SerialNumber,
    [property: JsonConverter(typeof(UpperSnakeCaseEnum<BookingStatus>))] BookingStatus Status,
    DateTime StartAt,
    string PatientName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PhoneLast4)
{
    internal static QueueItemResponse From(QueueEntry entry) => new(
        entry.Booking.Id,
        entry.Booking.SerialNumber,
        entry.Booking.Status,
        entry.Booking.Slot.StartAt,
        entry.PatientName,
        entry.PhoneLast4);
}
