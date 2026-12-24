using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

/// <summary>Replaces every field of a category.</summary>
public sealed class UpdateCategoryHandler(IUnitOfWork unitOfWork, ICategoryRepository categories)
{
    public async Task<Result<Category>> HandleAsync(string id, CategoryInput request, CancellationToken cancellationToken)
    {
        var input = request.Normalized();
        if (CategoryInputValidator.Instance.Validate(input) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        return await unitOfWork.RunAsync<Result<Category>>(
            async (transaction, cancel) =>
            {
                if (await categories.FindAsync(id, cancel) is not { } before)
                {
                    return CategoryErrors.NotFound;
                }

                var after = new Category(before.Id, input.Name, input.Description, input.ParentId, input.Active, input.SortOrder);
                var changed = ChangedFields(before, after);
                if (changed.Length == 0)
                {
                    return before;
                }

                if (after.ParentId is { } parentId && parentId != before.ParentId
                    && await FindParentProblemAsync(after.Id, parentId, cancel) is { } problem)
                {
                    return problem;
                }

                await categories.SaveAsync(after, cancel);
                transaction.Audit(new AuditEntry("CATEGORY_UPDATED", "category", after.Id, changed));
                return after;
            },
            cancellationToken);
    }

    private async Task<Error?> FindParentProblemAsync(string id, string parentId, CancellationToken cancellationToken)
    {
        var parent = await categories.LockAsync(parentId, cancellationToken);
        return parent switch
        {
            null => CategoryErrors.ParentUnknown,
            { CanBeParent: false } => CategoryErrors.ParentIsSubcategory,
            _ when parent.Id == id => CategoryErrors.ParentIsSelf,
            _ => await categories.HasSubcategoriesAsync(id, cancellationToken) ? CategoryErrors.HasSubcategories : null,
        };
    }

    private static string[] ChangedFields(Category before, Category after) =>
    [
        .. before.Name == after.Name ? [] : new[] { "name" },
        .. before.Description == after.Description ? [] : new[] { "description" },
        .. before.ParentId == after.ParentId ? [] : new[] { "parentId" },
        .. before.Active == after.Active ? [] : new[] { "active" },
        .. before.SortOrder == after.SortOrder ? [] : new[] { "sortOrder" },
    ];
}
