using System.Text;

namespace MediCareLocal.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string SigningKey { get; set; } = "";
}

public sealed class FieldOptions
{
    public const string Section = "Fields";

    public string EncryptionKey { get; set; } = "";
}

internal static class KeyRules
{
    public const string Message = "needs at least 32 characters, and in production not the example value.";

    private const int ShortestKey = 32;

    // The example of .env.example is public, so anyone could sign a login with it.
    public static bool IsGood(string key, bool isProduction) =>
        Encoding.UTF8.GetByteCount(key) >= ShortestKey
        && !(isProduction && key.StartsWith("change-me", StringComparison.OrdinalIgnoreCase));
}
