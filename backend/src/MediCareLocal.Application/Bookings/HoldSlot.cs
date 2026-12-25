using System.Buffers.Text;
using System.Security.Cryptography;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Results;
using MediCareLocal.Application.Settings;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Bookings;

/// <param name="SlotId">The slot that the person picked.</param>
/// <param name="Device">From an earlier hold of this device. Empty when there is none.</param>
public sealed record HoldSlot(string SlotId, string? Device);

/// <param name="SlotId">The slot that is held.</param>
/// <param name="Token">The proof of the hold. Only its hash is stored, so it can never be shown again.</param>
/// <param name="Device">To send with the next hold.</param>
/// <param name="HeldAt">The time of the server.</param>
/// <param name="ExpiresAt">From this moment on, the slot is free again.</param>
public sealed record HeldSlot(string SlotId, string Token, string Device, DateTime HeldAt, DateTime ExpiresAt);

/// <summary>
/// Keeps a free slot for one person for some minutes, also before the login. A person is a device, and the
/// patient too when somebody is logged in, and each of them can hold one slot at a time.
/// </summary>
public sealed class HoldSlotHandler(
    IUnitOfWork unitOfWork,
    ISlotRepository slots,
    IPatientRepository patients,
    ISettings settings,
    ISecrets secrets,
    ICaller caller,
    TimeProvider time)
{
    private const int RandomBytes = 32;

    private static readonly Error Unavailable = new(ErrorCode.SlotUnavailable, "This slot is not free.");
    private static readonly Error OneAtATime = new(ErrorCode.HoldLimitReached, "This person holds a slot already.");
    private static readonly Error NotActive = new(ErrorCode.Forbidden, "The account of this patient is not active.");

    public async Task<Result<HeldSlot>> HandleAsync(HoldSlot command, CancellationToken cancellationToken)
    {
        var device = string.IsNullOrEmpty(command.Device) ? NewSecret() : command.Device;
        var token = NewSecret();
        var holdTime = TimeSpan.FromMinutes((await settings.ReadAsync(cancellationToken)).HoldMinutes);
        return await unitOfWork.RunAsync(
            (transaction, cancel) => HoldAsync(transaction, command.SlotId, device, token, holdTime, cancel), cancellationToken);
    }

    private async Task<Result<HeldSlot>> HoldAsync(
        ITransaction transaction, string slotId, string device, string token, TimeSpan holdTime, CancellationToken cancellationToken)
    {
        var patientId = caller.Tenant.PatientId;
        if (patientId is not null
            && await patients.FindAsync(patientId, cancellationToken) is not { Status: PatientStatus.Active })
        {
            return NotActive;
        }

        // Read here, because the work runs again after a collision, and the time goes on.
        var now = time.GetUtcNow().UtcDateTime;
        var hold = new NewHold(slotId, secrets.Hash(HoldSecrets.Token, token), now, now + holdTime);
        if (!await slots.HoldAsync(hold, cancellationToken) || !await slots.IsPublicAsync(slotId, cancellationToken))
        {
            return Unavailable;
        }

        if (!await slots.AddOwnerAsync(secrets.Hash(HoldSecrets.Device, device), hold, cancellationToken)
            || (patientId is not null
                && !await slots.AddOwnerAsync(secrets.Hash(HoldSecrets.Patient, patientId), hold, cancellationToken)))
        {
            return OneAtATime;
        }

        transaction.Audit(new AuditEntry("SLOT_HELD", "slot", slotId, "status"));
        return new HeldSlot(slotId, token, device, now, hold.ExpiresAt);
    }

    private static string NewSecret() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(RandomBytes));
}

/// <summary>What a hash is for, so that a value of one kind never works as another.</summary>
internal static class HoldSecrets
{
    public const string Token = "hold.token";
    public const string Device = "hold.device";
    public const string Patient = "hold.patient";
}
