namespace MediCareLocal.Application.Auth;

public interface IPasswords
{
    string Hash(string password);

    /// <summary>
    /// False when there is no hash, after the same work. Otherwise the response time would tell who
    /// has an account.
    /// </summary>
    bool Matches(string password, string? hash);
}

/// <summary>Knows passwords that were stolen from other sites. Attackers try those first.</summary>
public interface ILeakedPasswords
{
    /// <summary>False also when the list cannot be reached, so that people can still set a password.</summary>
    Task<bool> ContainsAsync(string password, CancellationToken cancellationToken);
}
