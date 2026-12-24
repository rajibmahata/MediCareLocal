namespace MediCareLocal.Application.Auth;

/// <summary>Sends a login code by SMS. It does not use the outbox, because the code must arrive in seconds.</summary>
public interface IOtpSender
{
    Task SendAsync(string phone, string code, CancellationToken cancellationToken);
}
