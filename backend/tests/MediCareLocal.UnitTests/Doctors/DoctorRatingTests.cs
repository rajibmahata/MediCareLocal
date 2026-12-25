using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.UnitTests.Doctors;

/// <summary>BR-9 and QA-SEARCH-03.</summary>
public sealed class DoctorRatingTests
{
    [Fact]
    public void Score_OfFortyRatingsOf48_IsHigherThanOfASingle5()
    {
        const double platformAverage = 4.2;

        Assert.Equal((21 + 192) / 45.0, new DoctorRating(192, 40).Score(platformAverage), 9);
        Assert.Equal((21 + 5) / 6.0, new DoctorRating(5, 1).Score(platformAverage), 9);
        Assert.True(new DoctorRating(192, 40).Score(platformAverage) > new DoctorRating(5, 1).Score(platformAverage));
    }

    [Fact]
    public void Score_WithoutRatings_IsThePlatformAverage() => Assert.Equal(4.2, new DoctorRating(0, 0).Score(4.2), 9);

    [Theory]
    [InlineData(0, 0, null)]
    [InlineData(5, 1, 5.0)]
    [InlineData(447, 100, 4.5)]
    [InlineData(17, 4, 4.3)]
    public void Average_HasOneDecimal_AndIsEmptyWithoutRatings(int sum, int count, double? expected) =>
        Assert.Equal(expected, new DoctorRating(sum, count).Average);
}
