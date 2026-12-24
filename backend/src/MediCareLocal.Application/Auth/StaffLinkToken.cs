namespace MediCareLocal.Application.Auth;

/// <summary>
/// The secret part of a link. It is calculated from the id of the link and the key of the server, so
/// it is stored nowhere: the worker makes it again when it sends the message.
/// </summary>
public sealed class StaffLinkToken(ISecrets secrets, IAppInfo app)
{
    private const char Separator = '.';

    /// <summary>
    /// The address in the message. The token comes after <c>#</c>, which a browser never sends, so it
    /// reaches no access log and no other site.
    /// </summary>
    public string AddressOf(string linkId) =>
        $"{app.PublicUrl}/set-password#token={linkId}{Separator}{secrets.Hash(StaffSecrets.Link, linkId)}";

    /// <summary>The id of the link, or nothing when the token was not made by this server.</summary>
    public string? Read(string token)
    {
        var parts = token.Split(Separator);
        return parts.Length == 2 && secrets.HashMatches(StaffSecrets.Link, parts[0], parts[1]) ? parts[0] : null;
    }
}
