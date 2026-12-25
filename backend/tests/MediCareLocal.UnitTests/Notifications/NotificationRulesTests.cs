using System.Globalization;
using System.Text;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Infrastructure.Messaging;

namespace MediCareLocal.UnitTests.Notifications;

public sealed class NotificationRulesTests
{
    [Fact]
    public void RetryDelays_AreTheOnesOfTheDocument()
    {
        Assert.Equal([0.5, 2, 10, 60, 360], new NotificationQueueOptions().RetryDelays.Select(delay => delay.TotalMinutes));
        Assert.Equal(6, NotificationRules.MaxTries);
    }

    /// <summary>In UTC. India is 5 hours and 30 minutes ahead.</summary>
    [Theory]
    [InlineData("2027-01-30T02:29:59Z", "2027-01-30T02:30:00Z")]
    [InlineData("2027-01-30T02:30:00Z", "2027-01-30T02:30:00Z")]
    [InlineData("2027-01-30T15:29:59Z", "2027-01-30T15:29:59Z")]
    [InlineData("2027-01-30T15:30:00Z", "2027-01-31T02:30:00Z")]
    [InlineData("2027-01-30T18:31:00Z", "2027-01-31T02:30:00Z")]
    public void NextAllowed_IsNeverBetween9PmAnd8Am(string from, string allowed) =>
        Assert.Equal(DateTimeOffset.Parse(allowed, CultureInfo.InvariantCulture).UtcDateTime, NotificationRules.NextAllowed(DateTimeOffset.Parse(from, CultureInfo.InvariantCulture).UtcDateTime));

    [Theory]
    [InlineData("Dr. Sen is late")]
    [InlineData("9830012345")]
    public void Codes_WhenTheyAreText_AreRefused(string text)
    {
        Assert.Throws<ArgumentException>(() => SendResult.Failed(text));
        Assert.Throws<ArgumentException>(() => SendResult.Rejected(text));
        Assert.Throws<ArgumentException>(() =>
            PlannedNotification.Skip(new Recipient(RecipientType.Patient, "p1"), NotificationChannel.Sms, text));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"eventId":"e1","type":"BOOKING_CONFIRMED"}""")]
    public void EventMessage_WhenItIsNotOurs_IsNotRead(string body) =>
        Assert.Null(EventMessage.Read(Encoding.UTF8.GetBytes(body)));
}
