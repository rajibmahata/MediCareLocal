using System.Text;
using System.Text.Json;
using MediCareLocal.Application.Auth;
using MediCareLocal.Domain.Auth;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace MediCareLocal.Infrastructure.Auth;

/// <summary>Signed tokens that live 15 minutes. They hold ids, a role and permissions, and no personal data.</summary>
public sealed class AccessTokens(IOptions<JwtOptions> options, TimeProvider time) : IAccessTokens
{
    public const string SubjectClaim = "sub";
    public const string RoleClaim = "role";
    public const string ClinicClaim = "clinicId";
    public const string DoctorClaim = "doctorId";
    public const string PermissionClaim = "permission";

    private const string Party = "medicarelocal";
    private static readonly TimeSpan ValidFor = TimeSpan.FromMinutes(15);

    private readonly JsonWebTokenHandler _handler = new() { SetDefaultTimesOnTokenCreation = false };

    public AccessToken Issue(string userId, UserRole role, StaffScope? scope = null)
    {
        var claims = new Dictionary<string, object> { [SubjectClaim] = userId, [RoleClaim] = NameOf(role) };
        if (scope?.ClinicId is { } clinicId)
        {
            claims[ClinicClaim] = clinicId;
        }

        if (scope?.DoctorId is { } doctorId)
        {
            claims[DoctorClaim] = doctorId;
        }

        if (scope?.Permissions is { Count: > 0 } permissions)
        {
            claims[PermissionClaim] = permissions;
        }

        // A token counts in whole seconds, and the answer must not promise more than the token holds.
        var now = DateTimeOffset.FromUnixTimeSeconds(time.GetUtcNow().ToUnixTimeSeconds()).UtcDateTime;
        var expiresAt = now + ValidFor;
        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Party,
            Audience = Party,
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            Claims = claims,
            SigningCredentials = new SigningCredentials(SigningKey(options.Value), SecurityAlgorithms.HmacSha256),
        });
        return new AccessToken(token, expiresAt, role);
    }

    /// <summary>The role as it is written in a token, such as <c>CLINIC_ADMIN</c>.</summary>
    public static string NameOf(UserRole role) => JsonNamingPolicy.SnakeCaseUpper.ConvertName(role.ToString());

    /// <summary>What a token must have before the API believes it.</summary>
    public static TokenValidationParameters Rules(JwtOptions options) => new()
    {
        ValidIssuer = Party,
        ValidAudience = Party,
        IssuerSigningKey = SigningKey(options),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        NameClaimType = SubjectClaim,
        RoleClaimType = RoleClaim,
        ClockSkew = TimeSpan.Zero,
    };

    private static SymmetricSecurityKey SigningKey(JwtOptions options) => new(Encoding.UTF8.GetBytes(options.SigningKey));
}
