using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Auth;

namespace MediCareLocal.Application.Auth;

/// <param name="RefreshToken">From the cookie. Empty when there is none.</param>
/// <param name="Everywhere">On every device, and not only on this one.</param>
public sealed record Logout(string? RefreshToken, bool Everywhere);

/// <summary>Ends the session of this device, or all sessions of the person.</summary>
public sealed class LogoutHandler(IUnitOfWork unitOfWork, UserSessions sessions, ICaller caller)
{
    public Task<Result> HandleAsync(Logout request, CancellationToken cancellationToken) =>
        unitOfWork.RunAsync((transaction, cancel) => EndAsync(transaction, request, cancel), cancellationToken);

    private async Task<Result> EndAsync(ITransaction transaction, Logout request, CancellationToken cancellationToken)
    {
        // The cookie can belong to somebody who logged in later in the same browser. That session ends
        // too, because the person at this device wants to leave nothing behind.
        if (!string.IsNullOrEmpty(request.RefreshToken)
            && await sessions.FindAsync(request.RefreshToken, cancellationToken) is { } token)
        {
            await sessions.EndAsync(transaction, token, "SESSION_ENDED", cancellationToken);
        }

        if (request.Everywhere)
        {
            var userType = caller.Actor.Type == ActorType.Patient ? UserType.Patient : UserType.Staff;
            var userId = caller.Actor.Id ?? throw new InvalidOperationException("Logout needs a person who is logged in.");
            await sessions.EndAllAsync(transaction, userType, userId, cancellationToken);
        }

        return Result.Success();
    }
}
