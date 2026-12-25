using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>
/// Everything here takes part in the transaction of the unit of work, apart from
/// <see cref="ReadAdminsAsync"/>, <see cref="ReadApproversAsync"/>, <see cref="HasAcceptedInvitationAsync"/> and
/// <see cref="ReadAcceptedDoctorAsync"/>, which are for messages and for showing something.
/// </summary>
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

    /// <summary>Every root admin, also those who cannot log in.</summary>
    Task<IReadOnlyList<StaffUser>> FindRootAdminsAsync(CancellationToken cancellationToken);

    Task AddAsync(StaffUser user, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the login fields, the status, the permissions and the email. The write always happens, so that two logins of one
    /// person at the same moment collide and run one after the other.
    /// </summary>
    Task SaveAsync(StaffUser user, CancellationToken cancellationToken);

    /// <summary>Only for an account that nobody ever used.</summary>
    Task RemoveAsync(StaffUser user, CancellationToken cancellationToken);

    /// <summary>The root admins first, and then the admins by email. Also those who cannot log in.</summary>
    Task<IReadOnlyList<StaffUser>> ReadAdminsAsync(CancellationToken cancellationToken);

    /// <summary>The root admins, and the admins who may approve. Only those who can log in.</summary>
    Task<IReadOnlyList<StaffContact>> ReadApproversAsync(CancellationToken cancellationToken);

    /// <summary>Whether the person with this email has opened the invitation to this clinic.</summary>
    Task<bool> HasAcceptedInvitationAsync(string email, string clinicId, CancellationToken cancellationToken);

    /// <summary>The login of a doctor who has opened the invitation. Before that, nobody has proved that the email is right.</summary>
    Task<StaffContact?> ReadAcceptedDoctorAsync(string doctorId, CancellationToken cancellationToken);
}

/// <summary>A class and not a record, because a record prints its values.</summary>
public sealed class StaffContact(string id, string email)
{
    public string Id { get; } = id;

    public string Email { get; } = email;
}
