using MediCareLocal.Application.Auth;

namespace MediCareLocal.UnitTests.Auth;

public sealed class TotpTests
{
    // The secret of RFC 6238, "12345678901234567890", in base32.
    private const string Secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1234567890, "005924")]
    [InlineData(20000000000, "353130")]
    public void Code_IsTheOneOfTheStandard(long seconds, string expected) =>
        Assert.Equal(expected, Totp.Code(Secret, At(seconds)));

    [Theory]
    [InlineData(-60, false)]
    [InlineData(-30, true)]
    [InlineData(0, true)]
    [InlineData(30, true)]
    [InlineData(60, false)]
    public void Match_AcceptsOneStepOfClockDifference(int seconds, bool expected)
    {
        var now = At(1111111109);

        var step = Totp.Match(Secret, Totp.Code(Secret, now.AddSeconds(seconds)), now, after: 0);

        Assert.Equal(expected, step is not null);
    }

    [Fact]
    public void Match_RefusesACodeThatWasUsed()
    {
        var now = At(1111111109);
        var step = Totp.Match(Secret, Totp.Code(Secret, now), now, after: 0);

        Assert.Null(Totp.Match(Secret, Totp.Code(Secret, now), now, after: step!.Value));
    }

    [Fact]
    public void NewSecret_Has160BitsAndIsReadable()
    {
        var secret = Totp.NewSecret();

        Assert.Matches("^[A-Z2-7]{32}$", secret);
        Assert.NotEqual(secret, Totp.NewSecret());
        Assert.NotNull(Totp.Match(secret, Totp.Code(secret, At(59)), At(59), after: 0));
    }

    [Fact]
    public void Uri_EscapesNameAndEmail() =>
        Assert.Equal(
            "otpauth://totp/My%20App:a%2Bb%40example.com?secret=ABC&issuer=My%20App", Totp.Uri("ABC", "My App", "a+b@example.com"));

    private static DateTime At(long seconds) => DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;
}
