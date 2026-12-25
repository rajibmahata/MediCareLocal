namespace MediCareLocal.Domain.Doctors;

/// <summary>
/// A group of doctors, such as Dentist. The tree has two levels: a category with a parent is a
/// subcategory, and cannot be a parent itself. An inactive one is hidden from the public, together with
/// its subcategories. Among categories with the same parent, the lowest sort order comes first.
/// </summary>
public sealed record Category(string Id, LocalText Name, LocalText Description, string? ParentId, bool Active, int SortOrder)
{
    public bool CanBeParent => ParentId is null;

    /// <summary>Every category is followed by its subcategories.</summary>
    public static IReadOnlyList<Category> InTreeOrder(IEnumerable<Category> categories)
    {
        var byParent = categories
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Id, StringComparer.Ordinal)
            .ToLookup(category => category.ParentId);
        return [.. byParent[null].SelectMany(parent => byParent[parent.Id].Prepend(parent))];
    }

    /// <summary>In tree order, without what is inactive or belongs to an inactive category.</summary>
    public static IReadOnlyList<Category> VisibleToPublic(IEnumerable<Category> categories) =>
        InTreeOrder(categories.Where(category => category.Active));
}
