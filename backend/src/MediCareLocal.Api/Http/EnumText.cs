using System.Text.Json;
using System.Text.Json.Serialization;

namespace MediCareLocal.Api.Http;

/// <summary><c>ClinicAdmin</c> is <c>CLINIC_ADMIN</c> in JSON. Numbers are refused.</summary>
internal sealed class UpperSnakeCaseEnum<T>() : JsonStringEnumConverter<T>(JsonNamingPolicy.SnakeCaseUpper, allowIntegerValues: false)
    where T : struct, Enum;

/// <summary><c>En</c> is <c>en</c> in JSON. Numbers are refused.</summary>
internal sealed class LowerCaseEnum<T>() : JsonStringEnumConverter<T>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
    where T : struct, Enum;
