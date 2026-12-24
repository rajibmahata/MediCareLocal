using MediCareLocal.Application;
using Microsoft.Extensions.Options;

namespace MediCareLocal.Infrastructure;

public sealed class AppOptions
{
    public const string Section = "App";

    public string ProductName { get; set; } = "MediCareLocal";

    public string PublicUrl { get; set; } = "";

    internal bool HasValidPublicUrl() =>
        Uri.TryCreate(PublicUrl, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps);
}

internal sealed class AppInfo(IOptions<AppOptions> options) : IAppInfo
{
    public string ProductName => options.Value.ProductName;

    public string PublicUrl => options.Value.PublicUrl.TrimEnd('/');
}
