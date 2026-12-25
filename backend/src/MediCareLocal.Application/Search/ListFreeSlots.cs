using MediCareLocal.Application.Doctors;
using MediCareLocal.Application.Results;
using MediCareLocal.Domain;

namespace MediCareLocal.Application.Search;

/// <param name="DoctorSlug">From the address of the request.</param>
/// <param name="ClinicId">One of the clinics where the doctor works.</param>
/// <param name="Date">In India.</param>
public sealed record ListFreeSlots(string DoctorSlug, string ClinicId, DateOnly Date);

/// <summary>The free times of a doctor at one clinic on one day.</summary>
public sealed class ListFreeSlotsHandler(IPublicListing listing, IFreeTimes freeTimes, TimeProvider time)
{
    public async Task<Result<IReadOnlyList<FreeSlot>>> HandleAsync(ListFreeSlots request, CancellationToken cancellationToken)
    {
        if (await listing.FindDoctorAsync(request.DoctorSlug, cancellationToken) is not { } doctor
            || !(await listing.ClinicsOfAsync(doctor.Id, cancellationToken)).Any(clinic => clinic.Id == request.ClinicId))
        {
            return DoctorErrors.NotFound;
        }

        var now = time.GetUtcNow().UtcDateTime;

        // Also keeps the first and the last date of the calendar out of the calculation below.
        if (request.Date < IndiaTime.DateOf(now) || request.Date == DateOnly.MaxValue)
        {
            return Result.Success<IReadOnlyList<FreeSlot>>([]);
        }

        return Result.Success(await freeTimes.ListAsync(
            new Workplace(request.ClinicId, doctor.Id),
            now,
            IndiaTime.StartOf(request.Date),
            IndiaTime.StartOf(request.Date.AddDays(1)),
            cancellationToken));
    }
}
