namespace MediCareLocal.Domain.Search;

/// <summary>A point on the map of India.</summary>
public sealed record Location
{
    private Location(double latitude, double longitude) => (Latitude, Longitude) = (latitude, longitude);

    public double Latitude { get; }

    public double Longitude { get; }

    /// <summary>
    /// The point, or nothing when it is outside a box around India with its islands. That also
    /// catches 0,0 and a latitude and longitude that were swapped.
    /// </summary>
    public static Location? InIndia(double latitude, double longitude) =>
        latitude is >= 6 and <= 38 && longitude is >= 68 and <= 98 ? new Location(latitude, longitude) : null;
}
