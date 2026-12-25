namespace MediCareLocal.Domain.Doctors;

/// <summary>The ratings of a doctor, or of all doctors together. Hidden reviews count too (BR-8).</summary>
/// <param name="Sum">Of the stars.</param>
/// <param name="Count">Of the ratings.</param>
public readonly record struct DoctorRating(int Sum, int Count)
{
    // Every doctor starts as if this many people had given the average of the platform.
    private const int StartingRatings = 5;

    /// <summary>What people see, with one decimal. Empty without a rating.</summary>
    public double? Average => Count == 0 ? null : (double)Math.Round((decimal)Sum / Count, 1, MidpointRounding.AwayFromZero);

    /// <summary>
    /// The place of a doctor among others, highest first (BR-9). A single 5.0 does not beat forty ratings of 4.8,
    /// as long as the average of the platform is below about 4.75.
    /// </summary>
    public double Score(double platformAverage) => ((StartingRatings * platformAverage) + Sum) / (StartingRatings + Count);
}
