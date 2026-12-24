namespace MediCareLocal.Domain.Auth;

public enum StaffStatus
{
    Active,
    Suspended,
}

/// <summary>A person who logs in with email and password: doctors, clinic staff and admins.</summary>
public sealed class StaffUser(
    string id,
    string email,
    UserRole role,
    StaffScope scope,
    string? passwordHash,
    string? totpSecret,
    DateTime? totpConfirmedAt,
    long totpLastStep,
    int failedLogins,
    DateTime? lockedUntil,
    StaffStatus status)
{
    public const int MaxFailedLogins = 5;
    public static readonly TimeSpan LockedFor = TimeSpan.FromMinutes(15);

    public string Id { get; } = id;

    /// <summary>In lower case.</summary>
    public string Email { get; private set; } = email;

    public UserRole Role { get; } = role;

    public StaffScope Scope { get; private set; } = scope;

    /// <summary>Empty until the person has used the link of the invitation.</summary>
    public string? PasswordHash { get; private set; } = passwordHash;

    /// <summary>The secret of the authenticator app, encrypted. It counts from <see cref="TotpConfirmedAt"/> on.</summary>
    public string? TotpSecret { get; private set; } = totpSecret;

    public DateTime? TotpConfirmedAt { get; private set; } = totpConfirmedAt;

    /// <summary>The time step of the last code that logged in, so that no code logs in twice.</summary>
    public long TotpLastStep { get; private set; } = totpLastStep;

    /// <summary>Wrong passwords and codes since the last login.</summary>
    public int FailedLogins { get; private set; } = failedLogins;

    public DateTime? LockedUntil { get; private set; } = lockedUntil;

    public StaffStatus Status { get; private set; } = status;

    /// <summary>No login and no new access token.</summary>
    public bool IsSuspended => Status == StaffStatus.Suspended;

    /// <summary>These roles get no access without a second factor. For the others it is their choice.</summary>
    public bool NeedsTotp => Role is UserRole.ClinicAdmin or UserRole.Admin or UserRole.RootAdmin;

    /// <summary>Works for the platform, and not for a clinic or as a doctor.</summary>
    public bool IsPlatformAdmin => Role is UserRole.Admin or UserRole.RootAdmin;

    public bool HasTotp => TotpConfirmedAt is not null;

    /// <summary>Whether this account may have a session now. How the person proves who they are is another question.</summary>
    public bool MayHaveSession => !IsSuspended && PasswordHash is not null && (HasTotp || !NeedsTotp);

    /// <summary>
    /// Whether another invitation may take the email once the link has ended. Anyone can type an email at the
    /// registration of a clinic, so only for clinic staff. An admin or a doctor is invited on purpose.
    /// </summary>
    public bool MayBeReplaced => PasswordHash is null && !IsSuspended && Role is UserRole.ClinicAdmin or UserRole.FrontDesk;

    /// <summary>A person who can set a password with a link, and who cannot log in before that.</summary>
    public static StaffUser Invite(string id, string email, UserRole role, StaffScope scope)
    {
        var fits = role switch
        {
            UserRole.Doctor => scope is { DoctorId: not null, ClinicId: null, Permissions.Count: 0 },
            UserRole.ClinicAdmin or UserRole.FrontDesk => scope is { ClinicId: not null, DoctorId: null, Permissions.Count: 0 },
            UserRole.Admin => scope is { ClinicId: null, DoctorId: null } && !scope.Permissions.Except(AdminPermissions.All).Any(),
            UserRole.RootAdmin => scope is { ClinicId: null, DoctorId: null, Permissions.Count: 0 },
            _ => false,
        };
        return fits
            ? new StaffUser(
                id, email, role, scope, passwordHash: null, totpSecret: null, totpConfirmedAt: null, totpLastStep: 0, failedLogins: 0, lockedUntil: null, StaffStatus.Active)
            : throw new ArgumentException($"This scope does not fit the role {role}.", nameof(scope));
    }

    public bool IsLocked(DateTime now) => LockedUntil > now;

    /// <summary>A wrong password or code. The fifth one in a row locks the account.</summary>
    public void CountFailedLogin(DateTime now)
    {
        FailedLogins++;
        if (FailedLogins >= MaxFailedLogins)
        {
            FailedLogins = 0;
            LockedUntil = now + LockedFor;
        }
    }

    /// <param name="totpStep">The time step of the code. Needed when there is a second factor.</param>
    public void LogIn(long? totpStep)
    {
        if (!MayHaveSession || (HasTotp && (totpStep is null || totpStep <= TotpLastStep)))
        {
            throw new InvalidOperationException("This login is not complete.");
        }

        TotpLastStep = totpStep ?? TotpLastStep;
        FailedLogins = 0;
        LockedUntil = null;
    }

    /// <summary>The person has proved the email address with a link, so a lock ends too. The second factor stays.</summary>
    public void SetPassword(string passwordHash)
    {
        PasswordHash = passwordHash;
        FailedLogins = 0;
        LockedUntil = null;
    }

    public void Suspend() => Status = StaffStatus.Suspended;

    public void Restore() => Status = StaffStatus.Active;

    public void StartTotp(string encryptedSecret)
    {
        // Otherwise a stolen password would be enough to replace the second factor.
        if (HasTotp)
        {
            throw new InvalidOperationException("The second factor is already set up.");
        }

        TotpSecret = encryptedSecret;
    }

    /// <summary>The person has shown a right code, so the authenticator app works.</summary>
    public void ConfirmTotp(DateTime now)
    {
        if (HasTotp || TotpSecret is null)
        {
            throw new InvalidOperationException("No setup of a second factor was started.");
        }

        TotpConfirmedAt = now;
    }

    /// <summary>
    /// The person has lost the authenticator app. The old password ends too, because the next setup asks for
    /// nothing else, and only the owner of the mailbox can choose a new one. Returns false, and changes nothing,
    /// when there is no second factor or the account is suspended.
    /// </summary>
    /// <param name="unknownPasswordHash">Of a random password that nobody has seen.</param>
    /// <param name="mayRepeat">Also when the app is already gone. Never for an account that has not been used yet.</param>
    public bool ResetTotp(string unknownPasswordHash, bool mayRepeat = false)
    {
        if (IsSuspended || PasswordHash is null || !(HasTotp || mayRepeat))
        {
            return false;
        }

        TotpSecret = null;
        TotpConfirmedAt = null;
        TotpLastStep = 0;
        SetPassword(unknownPasswordHash);
        return true;
    }

    /// <summary>Returns false, and changes nothing, when this is not an admin with a list of permissions.</summary>
    public bool ChangePermissions(IReadOnlyList<string> permissions)
    {
        if (Role != UserRole.Admin)
        {
            return false;
        }

        Scope = StaffScope.OfAdmin(AdminPermissions.InOrder(permissions));
        return true;
    }

    /// <summary>Only for an address that was typed wrong, before anyone used the account.</summary>
    public void CorrectEmail(string email)
    {
        if (PasswordHash is not null)
        {
            throw new InvalidOperationException("This account is in use.");
        }

        Email = email;
    }
}
