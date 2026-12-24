using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Doctors;

internal sealed class CategoryDocument
{
    public const string Collection = "categories";

    public ObjectId Id { get; init; }

    /// <summary>Text by language, such as <c>en</c> and <c>hi</c>.</summary>
    public required IReadOnlyDictionary<string, string> Name { get; init; }

    public required IReadOnlyDictionary<string, string> Description { get; init; }

    public ObjectId? ParentId { get; init; }

    public required bool Active { get; init; }

    public required int SortOrder { get; init; }

    public required DateTime CreatedAt { get; init; }

    public required DateTime UpdatedAt { get; init; }

    public int SchemaVersion { get; init; } = 1;
}
