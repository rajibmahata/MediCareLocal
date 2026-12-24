using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <summary>Invites staff. The use cases that create a clinic, a doctor or an admin call it inside their own transaction.</summary>
public sealed class StaffInvitations(IStaffUserRepository staff, IStaffLinkRepository links, TimeProvider time)
{
    public const string InvitedEvent = "STAFF_INVITED";
    public const string LinkId = "staffLinkId";

    private static readonly Error EmailInUse = new(ErrorCode.InUse, "This email already belongs to a staff account.");

    /// <summary>
    /// Creates the account and sends a link that works once, for 72 hours. Inviting the same person
    /// again before the first login sends a new link and ends the old one.
    /// </summary>
    /// <returns>The id of the staff user, or IN_USE when the email belongs to another account.</returns>
    public async Task<Result<string>> InviteAsync(
        ITransaction transaction, string email, UserRole role, StaffScope scope, CancellationToken cancellationToken)
    {
        email = StaffEmail.Normalize(email);
        var user = await staff.FindByEmailAsync(email, cancellationToken);
        if (user is null)
        {
            user = StaffUser.Invite(EntityId.New(), email, role, scope);
            await AddAsync(transaction, user, cancellationToken);
        }
        else if (user.PasswordHash is not null
            || user.Role != role
            || user.Scope.ClinicId != scope.ClinicId
            || user.Scope.DoctorId != scope.DoctorId
            || !user.Scope.Permissions.ToHashSet().SetEquals(scope.Permissions))
        {
            return EmailInUse;
        }

        await SendLinkAsync(transaction, user, cancellationToken);
        return user.Id;
    }

    /// <summary>
    /// Sends a new link to a person who has never logged in, and corrects the email when it was typed wrong.
    /// The caller checks that the account was never used.
    /// </summary>
    /// <returns>IN_USE when the new email belongs to another account.</returns>
    public async Task<Result> InviteAgainAsync(
        ITransaction transaction, StaffUser user, string email, CancellationToken cancellationToken)
    {
        if (user.PasswordHash is not null)
        {
            throw new InvalidOperationException("This account is in use.");
        }

        email = StaffEmail.Normalize(email);
        if (user.Email != email)
        {
            if (await staff.FindByEmailAsync(email, cancellationToken) is not null)
            {
                return EmailInUse;
            }

            user.CorrectEmail(email);
            await staff.SaveAsync(user, cancellationToken);
            transaction.Audit(new AuditEntry("STAFF_EMAIL_CORRECTED", "staffUser", user.Id, "email"));
        }

        await SendLinkAsync(transaction, user, cancellationToken);
        return Result.Success();
    }

    internal async Task AddAsync(ITransaction transaction, StaffUser user, CancellationToken cancellationToken)
    {
        await staff.AddAsync(user, cancellationToken);
        transaction.Audit(new AuditEntry(
            "STAFF_CREATED", "staffUser", user.Id, "email", "role", "clinicId", "doctorId", "permissions"));
    }

    /// <summary>A new link that is not sent. Older ones end.</summary>
    internal async Task<StaffLink> AddLinkAsync(ITransaction transaction, StaffUser user, CancellationToken cancellationToken)
    {
        await links.EndAllAsync(user.Id, cancellationToken);
        var link = StaffLink.ForInvitation(EntityId.New(), user.Id, time.GetUtcNow().UtcDateTime);
        await links.AddAsync(link, cancellationToken);
        transaction.Audit(new AuditEntry("STAFF_INVITED", "staffUser", user.Id));
        return link;
    }

    private async Task SendLinkAsync(ITransaction transaction, StaffUser user, CancellationToken cancellationToken)
    {
        var link = await AddLinkAsync(transaction, user, cancellationToken);
        transaction.Publish(new OutboxEvent(InvitedEvent, (LinkId, link.Id)));
    }
}
