using System.Diagnostics;
using System.Text.Json;
using MediCareLocal.Infrastructure.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace MediCareLocal.UnitTests.Logging;

public sealed class PrivateJsonFormatterTests
{
    private const string Id = "65f0c0ffee65f0c0ffee65f0";

    [Fact]
    public void Log_WithIds_KeepsThem()
    {
        var line = Written(log => log.Information("Booking {BookingId} confirmed in {Elapsed} ms, {StatusCode}", Id, 12.5, 201));

        Assert.Equal(Id, line.GetProperty("BookingId").GetString());
        Assert.Equal(12.5, line.GetProperty("Elapsed").GetDouble());
        Assert.Equal(201, line.GetProperty("StatusCode").GetInt32());
        Assert.Contains($"{Id}", line.GetProperty("@m").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Phone")]
    [InlineData("patient_email")]
    [InlineData("PatientName")]
    [InlineData("OTPCode")]
    [InlineData("AccessToken")]
    [InlineData("Password")]
    [InlineData("phonenumber")]
    [InlineData("ApiKey")]
    public void Log_WithAPersonalField_LosesTheFieldAndItsValue(string field)
    {
        var line = Written(log => log.Information("Saved {" + field + "} of {PatientId}", "Asha", Id));

        Assert.False(line.TryGetProperty(field, out _));
        Assert.Equal(Id, line.GetProperty("PatientId").GetString());
        Assert.DoesNotContain("Asha", line.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Log_WithAWholeObject_LosesOnlyItsPersonalFields()
    {
        var patient = new Patient(Id, "Asha Rao", "+919876543210");

        var line = Written(log => log.Information(
            "{@Patient} {Text1} {@List} {@Map}", patient, patient, new[] { patient }, new Dictionary<string, string> { ["phone"] = "+919876543210", ["id"] = Id }));

        Assert.Equal(Id, line.GetProperty("Patient").GetProperty("Id").GetString());
        Assert.Equal(Id, line.GetProperty("Map").GetProperty("id").GetString());
        AssertNothingPersonal(line);
    }

    [Theory]
    [InlineData("Call +919876543210")]
    [InlineData("Call 98765 43210")]
    [InlineData("Call 09876543210")]
    [InlineData("GET /x?phone=%2B919876543210")]
    [InlineData("Mail asha.rao@example.com")]
    [InlineData("""{"id":"1","name":"Asha Rao"}""")]
    [InlineData("name=Asha Rao")]
    [InlineData("""{"name":"Asha \"A\" Rao"}""")]
    [InlineData("""{\"name\":\"Asha Rao\"}""")]
    [InlineData("'name': 'Asha'")]
    [InlineData("Call 987-654-3210")]
    [InlineData("Call +91 9876 543210")]
    [InlineData("Call 00919876543210")]
    [InlineData("/p/phone-9876543210")]
    [InlineData("api_key=secret-value")]
    [InlineData("Bearer secret-value")]
    [InlineData("eyJhbGciOi.eyJzdWIiOi.secret-value")]
    [InlineData("mongodb://app:secret-value@mongodb:27017")]
    public void Log_WithPersonalDataInsideAText_LosesIt(string text)
    {
        AssertNothingPersonal(Written(log => log.Information("Note {Note}", text)));
        AssertNothingPersonal(Written(log => log.Write(LogEventLevel.Information, text.Replace("{", "{{", StringComparison.Ordinal))));
        AssertNothingPersonal(Written(log => log.Error(new InvalidOperationException(text), "Failed")));
    }

    [Fact]
    public void Log_WithPhonesAsKeys_KeepsTheLine()
    {
        AssertNothingPersonal(Written(log => log.Information(
            "{@Map}", new Dictionary<string, int> { ["+919876543210"] = 1, ["+919876543211"] = 2 })));
    }

    [Theory]
    [InlineData("a=")]
    [InlineData("-eyJ")]
    [InlineData("://a")]
    [InlineData("9 ")]
    public void Log_WithAVeryLongText_IsCutAndFast(string part)
    {
        var text = string.Concat(Enumerable.Repeat(part, 500_000));
        var watch = Stopwatch.StartNew();

        var line = Written(log => log.Error(new InvalidOperationException(text), "Note {Note}", text));

        Assert.InRange(line.ToString().Length, 1, 100_000);
        Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Log_WithAPhoneAsANumber_LosesIt()
    {
        AssertNothingPersonal(Written(log => log.Information("Note {Note}", 9876543210)));
    }

    [Fact]
    public void Log_WithADuplicateKeyErrorOfMongoDb_LosesTheStoredValue()
    {
        const string Message = """E11000 duplicate key error collection: medicarelocal.patients index: slug_1 dup key: { slug: "Asha Rao" }""";

        var line = Written(log => log.Error(new InvalidOperationException(Message), "Failed"));

        AssertNothingPersonal(line);
        Assert.Contains("medicarelocal.patients index: slug_1", line.GetProperty("@x").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Log_WithAnException_KeepsItsTypeAndPlace()
    {
        var error = Assert.Throws<InvalidOperationException>((Action)(() => throw new InvalidOperationException("Broken")));

        var text = Written(log => log.Error(error, "Failed")).GetProperty("@x").GetString();

        Assert.Equal(error.ToString(), text);
    }

    private static void AssertNothingPersonal(JsonElement line)
    {
        // Without the time of the line. Its fractions of a second can hold any four digits, such as 9876.
        var text = string.Join('\n', line.EnumerateObject().Where(field => field.Name != "@t").Select(field => $"{field.Name}: {field.Value}"));
        Assert.True(line.TryGetProperty("@t", out var time) && time.TryGetDateTime(out _));
        Assert.All(
            ["Asha", "asha", "Rao", "98765", "43210", "9876", "secret-value"],
            personal => Assert.DoesNotContain(personal, text, StringComparison.Ordinal));
    }

    private static JsonElement Written(Action<Logger> write)
    {
        using var output = new StringWriter();
        using (var logger = new LoggerConfiguration().WriteTo.Sink(new WriterSink(output)).CreateLogger())
        {
            write(logger);
        }

        return JsonDocument.Parse(output.ToString()).RootElement;
    }

    private sealed class WriterSink(TextWriter output) : ILogEventSink
    {
        private readonly PrivateJsonFormatter _formatter = new();

        public void Emit(LogEvent logEvent) => _formatter.Format(logEvent, output);
    }

    private sealed record Patient(string Id, string Name, string Phone);
}
