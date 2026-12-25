using MediCareLocal.Domain;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Search;

public enum AvailableIn
{
    Today,

    /// <summary>Today and the six days after it.</summary>
    Week,
}

/// <summary>What a person wants. A clinic is found when one of its doctors matches everything.</summary>
/// <param name="CategoryId">A category, together with its subcategories.</param>
/// <param name="Available">With a free time in this period.</param>
/// <param name="MaxFee">In rupees. A doctor who does not say the fee does not match.</param>
/// <param name="MinRating">Compared with the average that people see. A doctor without a rating does not match.</param>
public sealed record DoctorFilter(string? CategoryId = null, AvailableIn? Available = null, int? MaxFee = null, double? MinRating = null)
{
    private const int DaysOfWeek = 7;

    internal bool IsEmpty => this == new DoctorFilter();

    /// <summary>The first moment after the period, at midnight in India. Empty when any time is good.</summary>
    internal DateTime? FreeBefore(DateTime now) => Available switch
    {
        null => null,
        AvailableIn.Today => IndiaTime.StartOf(IndiaTime.DateOf(now).AddDays(1)),
        AvailableIn.Week => IndiaTime.StartOf(IndiaTime.DateOf(now).AddDays(DaysOfWeek)),
        _ => throw new InvalidOperationException("Unknown period."),
    };

    /// <summary>Everything except the free time.</summary>
    /// <param name="doctor">The doctor.</param>
    /// <param name="visible">The categories that the public may see.</param>
    internal bool Matches(WorkingDoctor doctor, IReadOnlyCollection<Category> visible) =>
        (MaxFee is null || doctor.Fee <= MaxFee)
        && (MinRating is null || doctor.Rating.Average >= MinRating)
        && (CategoryId is null || visible.Any(category =>
            category.Id == doctor.CategoryId && (category.Id == CategoryId || category.ParentId == CategoryId)));
}
