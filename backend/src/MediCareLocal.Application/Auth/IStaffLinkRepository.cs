using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>Everything here takes part in the transaction of the unit of work, apart from <see cref="ReadAsync"/>.</summary>
public interface IStaffLinkRepository
{
    Task AddAsync(StaffLink link, CancellationToken cancellationToken);

    Task<StaffLink?> FindAsync(string id, CancellationToken cancellationToken);

    /// <summary>Ends every open link of this person, whatever it was for.</summary>
    Task EndAllAsync(string staffUserId, CancellationToken cancellationToken);

    /// <summary>Whether this person can still use an invitation. The link of a password reset does not count.</summary>
    Task<bool> HasOpenInvitationAsync(string staffUserId, CancellationToken cancellationToken);

    /// <summary>For the message: the link and the email of its person. Nothing when one of them is missing.</summary>
    Task<StaffLinkRecipient?> ReadAsync(string id, CancellationToken cancellationToken);
}

/// <summary>A class and not a record, because a record prints its values.</summary>
public sealed class StaffLinkRecipient(StaffLink link, string email, UserRole role)
{
    public StaffLink Link { get; } = link;

    public string Email { get; } = email;

    public UserRole Role { get; } = role;
}
