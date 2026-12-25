using MediCareLocal.Application.Access;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Auth;

/// <summary>Invites staff. The use cases that create a clinic, a doctor or an admin call it inside their own transaction.</summary>
public sealed class StaffInvitations(
    IStaffUserRepository staff, IStaffLinkRepository links, IConsentRepository consents, ICaller caller, TimeProvider time)
{
    public const string InvitedEvent = "STAFF_INVITED";
    public const string LinkId = "staffLinkId";

    private static readonly Error EmailInUse = new(ErrorCode.InUse, "This email already belongs to a staff account.");

    /// <summary>
    /// Creates the account and sends a link that works once, for 72 hours. Inviting the same person
    /// again before the first login sends a new link and ends the old one. An invitation to a clinic that
    /// nobody accepted in time gives its email back, so a wrong or false registration does not block it.
    /// </summary>
    /// <returns>The id of the staff user, or IN_USE when the email belongs to another account.</returns>
    public async Task<Result<string>> InviteAsync(
        ITransaction transaction, string email, UserRole role, StaffScope scope, CancellationToken cancellationToken)
    {
        email = StaffEmail.Normalize(email);
        var user = await staff.FindByEmailAsync(email, cancellationToken);
        if (user is not null
            && !IsSameInvitation(user, role, scope)
            && user.MayBeReplaced
            && !await links.HasOpenAsync(user.Id, cancellationToken)
            && await TryRemoveAsync(transaction, user, cancellationToken))
        {
            user = null;
        }

        if (user is null)
        {
            user = StaffUser.Invite(EntityId.New(), email, role, scope);
            await AddAsync(transaction, user, cancellationToken);
        }
        else if (user.PasswordHash is not null || !IsSameInvitation(user, role, scope))
        {
            return EmailInUse;
        }

        var link = await AddLinkAsync(transaction, user, cancellationToken);
        transaction.Publish(new OutboxEvent(InvitedEvent, (LinkId, link.Id)));
        return user.Id;
    }

    /// <summary>Returns false when the caller may not take this email.</summary>
    private async Task<bool> TryRemoveAsync(ITransaction transaction, StaffUser user, CancellationToken cancellationToken)
    {
        // Only a clinic that registered itself has a consent before the first login. Without this check, anyone
        // could cut off the owner of a clinic that an admin created, by registering another one with that email.
        var granted = await consents.FindGrantedAsync(ConsentSubject.Staff, user.Id, cancellationToken);
        if (user.Role == UserRole.ClinicAdmin && granted.Count == 0 && caller.Tenant.Type != TenantType.Platform)
        {
            return false;
        }

        foreach (var consent in granted)
        {
            consent.Withdraw(time.GetUtcNow().UtcDateTime);
            await consents.SaveAsync(consent, cancellationToken);
            transaction.Audit(new AuditEntry("CONSENT_WITHDRAWN", "consent", consent.Id, "withdrawnAt"));
        }

        await staff.RemoveAsync(user, cancellationToken);
        transaction.Audit(new AuditEntry("STAFF_INVITATION_EXPIRED", "staffUser", user.Id));
        return true;
    }

    private static bool IsSameInvitation(StaffUser user, UserRole role, StaffScope scope) =>
        user.Role == role
        && user.Scope.ClinicId == scope.ClinicId
        && user.Scope.DoctorId == scope.DoctorId
        && user.Scope.Permissions.ToHashSet().SetEquals(scope.Permissions);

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
}
