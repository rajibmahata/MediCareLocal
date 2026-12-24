using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Privacy;

/// <summary>Everything here takes part in the transaction of the unit of work.</summary>
public interface IDataRequestRepository
{
    Task AddAsync(DataRequest request, CancellationToken cancellationToken);
}
