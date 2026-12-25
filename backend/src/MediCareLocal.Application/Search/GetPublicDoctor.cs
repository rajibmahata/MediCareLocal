using MediCareLocal.Application.Doctors;
using MediCareLocal.Application.Results;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Search;

/// <param name="Card">With the next free time at any clinic.</param>
/// <param name="Clinics">Where the doctor works, each with the next free time of this doctor there.</param>
public sealed record DoctorPage(DoctorCard Card, IReadOnlyList<ClinicCard> Clinics);

/// <summary>The public page of a doctor.</summary>
public sealed class GetPublicDoctorHandler(
    IPublicListing listing, IClinicSearch clinics, IFreeTimes freeTimes, ICategoryRepository categories, TimeProvider time)
{
    public async Task<Result<DoctorPage>> HandleAsync(string slug, CancellationToken cancellationToken)
    {
        if (await listing.FindDoctorAsync(slug, cancellationToken) is not { } doctor)
        {
            return DoctorErrors.NotFound;
        }

        var worksAt = await listing.ClinicsOfAsync(doctor.Id, cancellationToken);
        var places = worksAt.Select(clinic => new Workplace(clinic.Id, doctor.Id)).ToList();
        var next = await freeTimes.NextAsync(places, time.GetUtcNow().UtcDateTime, cancellationToken);
        var colleagues = await clinics.DoctorsAsync([.. worksAt.Select(clinic => clinic.Id)], cancellationToken);
        var visible = Category.VisibleToPublic(await categories.ListAsync(cancellationToken));
        return new DoctorPage(
            DoctorCard.Of(doctor, visible, next.Earliest(places)),
            [.. worksAt.Select(clinic => ClinicCard.Of(
                clinic, [.. colleagues[clinic.Id]], visible, next.Earliest([new Workplace(clinic.Id, doctor.Id)])))]);
    }
}
