using MediCareLocal.Application.Clinics;
using MediCareLocal.Application.Doctors;
using MediCareLocal.Application.Results;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Search;

/// <param name="Clinic">The clinic.</param>
/// <param name="Doctors">The best ranked first, each with the next free time at this clinic.</param>
public sealed record ClinicPage(ListedClinic Clinic, IReadOnlyList<DoctorCard> Doctors);

/// <summary>The public page of a clinic.</summary>
public sealed class GetPublicClinicHandler(IPublicListing listing, IFreeTimes freeTimes, ICategoryRepository categories, TimeProvider time)
{
    public async Task<Result<ClinicPage>> HandleAsync(string slug, CancellationToken cancellationToken)
    {
        if (await listing.FindClinicAsync(slug, cancellationToken) is not { } clinic)
        {
            return ClinicErrors.NotFound;
        }

        var doctors = await listing.DoctorsOfAsync(clinic.Id, cancellationToken);
        var next = await freeTimes.NextAsync(
            [.. doctors.Select(doctor => new Workplace(clinic.Id, doctor.Id))], time.GetUtcNow().UtcDateTime, cancellationToken);
        var visible = Category.VisibleToPublic(await categories.ListAsync(cancellationToken));
        return new ClinicPage(
            clinic, [.. doctors.Select(doctor => DoctorCard.Of(doctor, visible, next.Earliest([new Workplace(clinic.Id, doctor.Id)])))]);
    }
}
