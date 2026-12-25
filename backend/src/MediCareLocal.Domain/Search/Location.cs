namespace MediCareLocal.Domain.Search;

/// <summary>A point on the map of India.</summary>
public sealed record Location
{
    /// <summary>The usual average, for distances on a sphere.</summary>
    public const double EarthRadiusKm = 6371;

    private Location(double latitude, double longitude) => (Latitude, Longitude) = (latitude, longitude);

    public double Latitude { get; }

    public double Longitude { get; }

    /// <summary>
    /// The point, or nothing when it is outside a box around India with its islands. That also
    /// catches 0,0 and a latitude and longitude that were swapped.
    /// </summary>
    public static Location? InIndia(double latitude, double longitude) =>
        latitude is >= 6 and <= 38 && longitude is >= 68 and <= 98 ? new Location(latitude, longitude) : null;

    /// <summary>In a straight line, by the haversine formula.</summary>
    public double DistanceKmTo(Location other)
    {
        var north = double.DegreesToRadians(other.Latitude - Latitude);
        var east = double.DegreesToRadians(other.Longitude - Longitude);
        var part = Math.Pow(Math.Sin(north / 2), 2)
            + (Math.Cos(double.DegreesToRadians(Latitude)) * Math.Cos(double.DegreesToRadians(other.Latitude)) * Math.Pow(Math.Sin(east / 2), 2));
        return 2 * EarthRadiusKm * Math.Asin(Math.Sqrt(part));
    }
}
