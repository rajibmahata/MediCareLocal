namespace MediCareLocal.Domain.Doctors;

/// <summary>Which files are accepted. The content decides, because anyone can choose the name of a file.</summary>
public static class CertificateFile
{
    public const int LargestBytes = 5 * 1024 * 1024;

    public const string Jpeg = "image/jpeg";
    public const string Png = "image/png";
    public const string Pdf = "application/pdf";

    /// <summary>The type of the content, or nothing when it is not a JPEG, PNG or PDF.</summary>
    public static string? TypeOf(ReadOnlySpan<byte> content) =>
        content.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? Jpeg
        : content.StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]) ? Png
        : content.StartsWith("%PDF-"u8) ? Pdf
        : null;
}
