using FluentValidation;
using MediCareLocal.Application.Results;
using MediCareLocal.Domain;

namespace MediCareLocal.Application.Doctors;

/// <summary>Everything that an admin can fill in for a category.</summary>
public sealed record CategoryInput(LocalText Name, LocalText Description, string? ParentId, bool Active, int SortOrder)
{
    /// <summary>With clean texts, and the parent id written as we write ids, because upper case finds the same category.</summary>
    internal CategoryInput Normalized() =>
        this with { Name = Name.Trimmed(), Description = Description.Trimmed(), ParentId = ParentId?.ToLowerInvariant() };
}

internal sealed class CategoryInputValidator : AbstractValidator<CategoryInput>
{
    private const int LongestName = 80;
    private const int LongestDescription = 300;
    private const int HighestSortOrder = 9999;

    public static readonly CategoryInputValidator Instance = new();

    private CategoryInputValidator()
    {
        RuleFor(input => input.Name).SetValidator(new LocalTextValidator(LongestName));
        RuleFor(input => input.Description).SetValidator(new LocalTextValidator(LongestDescription));
        RuleFor(input => input.SortOrder).InclusiveBetween(0, HighestSortOrder).WithMessage($"Must be from 0 to {HighestSortOrder}.");
    }
}

internal sealed class LocalTextValidator : AbstractValidator<LocalText>
{
    public LocalTextValidator(int longest)
    {
        var tooLong = $"Must have at most {longest} characters.";
        RuleFor(text => text.En).NotEmpty().WithMessage("English is required.").MaximumLength(longest).WithMessage(tooLong);
        RuleFor(text => text.Hi).MaximumLength(longest).WithMessage(tooLong);
        RuleFor(text => text.Bn).MaximumLength(longest).WithMessage(tooLong);
        RuleFor(text => text.Ta).MaximumLength(longest).WithMessage(tooLong);
        RuleFor(text => text.Te).MaximumLength(longest).WithMessage(tooLong);
        RuleFor(text => text.Mr).MaximumLength(longest).WithMessage(tooLong);
    }
}

internal static class CategoryErrors
{
    public static readonly Error NotFound = new(ErrorCode.NotFound, "There is no such category.");
    public static readonly Error InUse = new(ErrorCode.InUse, "A doctor or a subcategory still has this category.");
    public static readonly Error ParentUnknown = Parent("There is no such category.");
    public static readonly Error ParentIsSubcategory = Parent("A subcategory cannot be a parent.");
    public static readonly Error ParentIsSelf = Parent("A category cannot be its own parent.");
    public static readonly Error HasSubcategories = Parent("A category with subcategories cannot have a parent.");

    private static Error Parent(string problem) => new(ErrorCode.ValidationFailed, "One or more fields are not valid.")
    {
        Fields = new Dictionary<string, string> { ["parentId"] = problem },
    };
}
