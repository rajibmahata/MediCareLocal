using MediCareLocal.Application.Search;
using MediCareLocal.Domain.Search;

namespace MediCareLocal.Application.Clinics;

/// <summary>Where the PIN code of a clinic is. Needs a unit of work.</summary>
public sealed class PinCentres(IPinCodeRepository pinCodes)
{
    /// <summary>Nothing when the PIN code is not in the directory, or none of its areas has a location.</summary>
    public async Task<Location?> FindAsync(string pinCode, CancellationToken cancellationToken) =>
        PinArea.CentreOf(await pinCodes.StartingWithAsync(pinCode, cancellationToken));
}
