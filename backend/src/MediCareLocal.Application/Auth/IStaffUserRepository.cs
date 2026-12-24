using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>Everything here takes part in the transaction of the unit of work.</summary>
public interface IStaffUserRepository
{
    /// <param name="email">As <see cref="StaffEmail.Normalize"/> writes it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<StaffUser?> FindByEmailAsync(string email, CancellationToken cancellationToken);

    Task<StaffUser?> FindAsync(string id, CancellationToken cancellationToken);

    /// <summary>The login of a doctor.</summary>
    Task<StaffUser?> FindOfDoctorAsync(string doctorId, CancellationToken cancellationToken);

    /// <summary>The first root admin, also when the invitation is still open.</summary>
    Task<StaffUser?> FindRootAdminAsync(CancellationToken cancellationToken);

    Task AddAsync(StaffUser user, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the login fields, the status and the email. The write always happens, so that two logins of one
    /// person at the same moment collide and run one after the other.
    /// </summary>
    Task SaveAsync(StaffUser user, CancellationToken cancellationToken);
}
