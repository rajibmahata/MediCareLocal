using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediCareLocal.Domain;

namespace MediCareLocal.Api.Http;

/// <summary>A text by language, as in the LocalText schema. Languages without a text are left out.</summary>
public sealed record LocalTextBody(
    // An empty text is refused by the use case, which says what is wrong with it.
    [Required(AllowEmptyStrings = true)] string En,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Hi = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Bn = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Ta = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Te = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Mr = null)
{
    internal static LocalTextBody From(LocalText text) => new(text.En, text.Hi, text.Bn, text.Ta, text.Te, text.Mr);

    internal LocalText ToText() => new(En, Hi, Bn, Ta, Te, Mr);
}
