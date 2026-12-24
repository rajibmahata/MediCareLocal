using MediCareLocal.Application.Results;
using MediCareLocal.Application.Transactions;

namespace MediCareLocal.Application.Doctors;

/// <summary>Deletes a category that no doctor and no subcategory has. A used one can be made inactive instead.</summary>
public sealed class DeleteCategoryHandler(IUnitOfWork unitOfWork, ICategoryRepository categories)
{
    public Task<Result> HandleAsync(string id, CancellationToken cancellationToken) =>
        unitOfWork.RunAsync<Result>(
            async (transaction, cancel) =>
            {
                if (await categories.FindAsync(id, cancel) is not { } category)
                {
                    return CategoryErrors.NotFound;
                }

                if (await categories.HasSubcategoriesAsync(category.Id, cancel) || await categories.HasDoctorsAsync(category.Id, cancel))
                {
                    return CategoryErrors.InUse;
                }

                await categories.DeleteAsync(category.Id, cancel);
                transaction.Audit(new AuditEntry("CATEGORY_DELETED", "category", category.Id));
                return Result.Success();
            },
            cancellationToken);
}
