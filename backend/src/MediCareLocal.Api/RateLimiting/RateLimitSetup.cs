using System.Net;
using System.Threading.RateLimiting;
using MediCareLocal.Api.Errors;
using Microsoft.Extensions.Options;

namespace MediCareLocal.Api.RateLimiting;

internal static class RateLimitSetup
{
    private const string Section = "RateLimits";
    private const int BytesOfIPv6Network = 8;

    public static IServiceCollection AddRateLimits(this IServiceCollection services)
    {
        foreach (var (policy, limit) in RateLimitPolicies.Defaults)
        {
            services.AddOptions<RateLimit>(policy)
                .Configure(options => (options.Requests, options.Window) = (limit.Requests, limit.Window))
                .BindConfiguration($"{Section}:{policy}")
                .Validate(o => o.Requests > 0 && o.Window > TimeSpan.Zero, $"{Section}:{policy} needs Requests and Window above zero.")
                .ValidateOnStart();
        }

        return services.AddRateLimiter(options =>
        {
            foreach (var policy in RateLimitPolicies.Defaults.Keys)
            {
                options.AddPolicy(policy, context => RateLimitPartition.GetFixedWindowLimiter(AddressOf(context), _ =>
                {
                    var limit = context.RequestServices.GetRequiredService<IOptionsMonitor<RateLimit>>().Get(policy);
                    return new() { PermitLimit = limit.Requests, Window = limit.Window };
                }));
            }

            options.OnRejected = async (context, _) =>
            {
                var error = ErrorStatus.ToError(StatusCodes.Status429TooManyRequests) with
                {
                    RetryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : TimeSpan.Zero,
                };
                await ErrorResponse.WriteAsync(context.HttpContext, error, StatusCodes.Status429TooManyRequests);
            };
        });
    }

    // One customer usually gets a whole /64 network of IPv6 addresses, so they count as one.
    private static IPAddress AddressOf(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress ?? IPAddress.None;
        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4();
        }

        var bytes = address.GetAddressBytes();
        if (bytes.Length > BytesOfIPv6Network)
        {
            bytes.AsSpan(BytesOfIPv6Network).Clear();
        }

        return new IPAddress(bytes);
    }
}
