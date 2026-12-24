using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Doctors;

namespace MediCareLocal.Application.Doctors;

public sealed class CreateCategoryHandler(IUnitOfWork unitOfWork, ICategoryRepository categories)
{
    public async Task<Result<Category>> HandleAsync(CategoryInput request, CancellationToken cancellationToken)
    {
        var input = request.Normalized();
        if (CategoryInputValidator.Instance.Validate(input) is { IsValid: false } invalid)
        {
            return invalid.ToError();
        }

        var category = new Category(EntityId.New(), input.Name, input.Description, input.ParentId, input.Active, input.SortOrder);
        return await unitOfWork.RunAsync<Result<Category>>(
            async (transaction, cancel) =>
            {
                if (category.ParentId is { } parentId)
                {
                    var parent = await categories.LockAsync(parentId, cancel);
                    if (parent is not { CanBeParent: true })
                    {
                        return parent is null ? CategoryErrors.ParentUnknown : CategoryErrors.ParentIsSubcategory;
                    }
                }

                await categories.AddAsync(category, cancel);
                transaction.Audit(new AuditEntry(
                    "CATEGORY_CREATED", "category", category.Id, "name", "description", "parentId", "active", "sortOrder"));
                return category;
            },
            cancellationToken);
    }
}
