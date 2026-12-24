using MediCareLocal.Domain.Search;

namespace MediCareLocal.UnitTests.Search;

public sealed class PinCentreTests
{
    [Fact]
    public void Distance_BetweenKolkataAndDelhi_IsAbout1300Km()
    {
        var kolkata = Location.InIndia(22.5726, 88.3639)!;
        var delhi = Location.InIndia(28.6139, 77.2090)!;

        Assert.Equal(1305, kolkata.DistanceKmTo(delhi), 5.0);
        Assert.Equal(0, delhi.DistanceKmTo(delhi));
    }

    [Fact]
    public void Centre_IsBetweenTheAreasThatHaveALocation()
    {
        var centre = PinArea.CentreOf([Area("A", 22.50, 88.40), Area("B", 22.60, 88.50), Area("C")]);

        Assert.Equal(22.55, centre!.Latitude, 1e-9);
        Assert.Equal(88.45, centre.Longitude, 1e-9);
    }

    [Fact]
    public void Centre_DoesNotMoveWithOneLocationThatIsFarOff()
    {
        var centre = PinArea.CentreOf([Area("A", 22.58, 88.41), Area("B", 22.59, 88.42), Area("C", 28.61, 77.20)]);

        Assert.True(centre!.DistanceKmTo(Location.InIndia(22.58, 88.41)!) < 2);
    }

    [Fact]
    public void Centre_WithoutAnyLocation_IsUnknown()
    {
        Assert.Null(PinArea.CentreOf([]));
        Assert.Null(PinArea.CentreOf([Area("A")]));
    }

    private static PinArea Area(string name, double? latitude = null, double? longitude = null) => PinArea.Stored(
        new PinAreaKey("700091", name, "Kolkata"),
        "West Bengal",
        latitude is null ? null : Location.InIndia(latitude.Value, longitude!.Value));
}
