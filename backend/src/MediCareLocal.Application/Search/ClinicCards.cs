using MediCareLocal.Domain;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Search;

/// <param name="Clinic">The clinic.</param>
/// <param name="DoctorCount">All verified doctors, whatever the filters are.</param>
/// <param name="Specialties">Of all these doctors.</param>
/// <param name="NextFreeAt">In UTC. Of the doctors who match the filters. Empty when they have no free time.</param>
public sealed record ClinicCard(FoundClinic Clinic, int DoctorCount, IReadOnlyList<LocalText> Specialties, DateTime? NextFreeAt)
{
    internal static ClinicCard Of(
        FoundClinic clinic, IReadOnlyCollection<WorkingDoctor> doctors, IEnumerable<Category> visible, DateTime? nextFreeAt)
    {
        var used = doctors.Select(doctor => doctor.CategoryId).ToHashSet();
        return new ClinicCard(
            clinic, doctors.Count, [.. visible.Where(category => used.Contains(category.Id)).Select(category => category.Name)], nextFreeAt);
    }
}

/// <summary>A doctor on the page of a clinic, or at the top of their own page.</summary>
/// <param name="Doctor">The doctor.</param>
/// <param name="Category">Empty when the category is hidden.</param>
/// <param name="NextFreeAt">In UTC.</param>
public sealed record DoctorCard(ListedDoctor Doctor, LocalText? Category, DateTime? NextFreeAt)
{
    internal static DoctorCard Of(ListedDoctor doctor, IEnumerable<Category> visible, DateTime? nextFreeAt) => new(
        doctor, visible.FirstOrDefault(category => category.Id == doctor.Identity.CategoryId)?.Name, nextFreeAt);
}

internal static class FreeTimes
{
    /// <summary>The earliest free time of some doctors, or of one doctor at some clinics.</summary>
    public static DateTime? Earliest(this IReadOnlyDictionary<Workplace, DateTime> next, IEnumerable<Workplace> places) =>
        places.Where(next.ContainsKey).Select(place => (DateTime?)next[place]).Min();
}
