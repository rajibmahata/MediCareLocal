using MediCareLocal.Application.Transactions;

namespace MediCareLocal.UnitTests.Transactions;

public sealed class RecordTests
{
    private const string Id = "65f0c0ffee65f0c0ffee65f0";

    [Theory]
    [InlineData("+919876543210")]
    [InlineData("9876543210")]
    [InlineData("asha@example.com")]
    [InlineData("Asha Rao")]
    [InlineData("Asha")]
    [InlineData("Asha.Rao")]
    [InlineData("otp:9876543210")]
    [InlineData("p9876543210")]
    [InlineData("pinCodes:9876543210")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.c2ln")]
    [InlineData("")]
    public void Ids_ThatLookLikePersonalData_AreRefusedAndNotRepeated(string value)
    {
        var errors = new[]
        {
            Assert.Throws<ArgumentException>(() => new AuditEntry("PATIENT_UPDATED", "patient", value)),
            Assert.Throws<ArgumentException>(() => new OutboxEvent("PATIENT_UPDATED", ("patientId", value))),
        };

        Assert.All(errors, error => Assert.True(value.Length == 0 || !error.Message.Contains(value, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("phone=+919876543210")]
    [InlineData("asha@example.com")]
    [InlineData("Asha")]
    public void ChangedFields_WithAValue_AreRefused(string field)
    {
        Assert.Throws<ArgumentException>(() => new AuditEntry("PATIENT_UPDATED", "patient", Id, field));
    }

    [Theory]
    [InlineData(Id)]
    [InlineData("serial:65f0c0ffee65f0c0ffee65f0:65f0c0ffee65f0c0ffee65f1:2026-12-24")]
    [InlineData("pinCodes:700")]
    [InlineData("booking.maxUpcoming")]
    public void Ids_OfOurCollections_AreAccepted(string id)
    {
        var entry = new AuditEntry("SETTING_UPDATED", "setting", id, "value", "address.pinCode");

        Assert.Equal(id, entry.EntityId);
        Assert.Equal(["value", "address.pinCode"], entry.ChangedFields);
    }
}
