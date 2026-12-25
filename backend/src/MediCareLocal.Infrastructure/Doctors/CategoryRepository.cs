using MediCareLocal.Application.Doctors;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Doctors;

internal sealed class CategoryRepository(IMongoDatabase database, MongoSession session, TimeProvider time) : ICategoryRepository
{
    public const string Doctors = "doctors";
    public const string DoctorCategoryId = "categoryId";

    // Admins make every category by hand, so this is never reached.
    private const int MostCategories = 1000;

    private static readonly ProjectionDefinition<CategoryDocument, CategoryDocument> CategoryFields =
        Builders<CategoryDocument>.Projection
            .Include(category => category.Name)
            .Include(category => category.Description)
            .Include(category => category.ParentId)
            .Include(category => category.Active)
            .Include(category => category.SortOrder);

    private readonly IMongoCollection<CategoryDocument> _categories =
        database.GetCollection<CategoryDocument>(CategoryDocument.Collection);

    public async Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken)
    {
        var found = await _categories
            .Find(FilterDefinition<CategoryDocument>.Empty)
            .Project(CategoryFields)
            .Limit(MostCategories)
            .ToListAsync(cancellationToken);
        return [.. found.Select(ToCategory)];
    }

    public async Task<Category?> FindAsync(string id, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out var categoryId))
        {
            return null;
        }

        var found = await _categories
            .Find(session.ForRead(), category => category.Id == categoryId)
            .SingleOrDefaultAsync(cancellationToken);
        return found is null ? null : ToCategory(found);
    }

    public async Task<Category?> LockAsync(string id, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out var categoryId))
        {
            return null;
        }

        var found = await _categories.FindOneAndUpdateAsync<CategoryDocument>(
            session.ForWrite(),
            category => category.Id == categoryId,
            Builders<CategoryDocument>.Update.Inc(category => category.LockVersion, 1),
            cancellationToken: cancellationToken);
        return found is null ? null : ToCategory(found);
    }

    public Task<bool> HasSubcategoriesAsync(string id, CancellationToken cancellationToken)
    {
        var parentId = ObjectId.Parse(id);
        return _categories.Find(session.ForRead(), category => category.ParentId == parentId).Limit(1).AnyAsync(cancellationToken);
    }

    public Task<bool> HasDoctorsAsync(string id, CancellationToken cancellationToken) =>
        database.GetCollection<BsonDocument>(Doctors)
            .Find(session.ForRead(), Builders<BsonDocument>.Filter.Eq(DoctorCategoryId, ObjectId.Parse(id)))
            .Limit(1)
            .AnyAsync(cancellationToken);

    public Task AddAsync(Category category, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return _categories.InsertOneAsync(
            session.ForWrite(),
            new CategoryDocument
            {
                Id = ObjectId.Parse(category.Id),
                Name = ToStored(category.Name),
                Description = ToStored(category.Description),
                ParentId = ToStored(category.ParentId),
                Active = category.Active,
                SortOrder = category.SortOrder,
                CreatedAt = now,
                UpdatedAt = now,
            },
            cancellationToken: cancellationToken);
    }

    public Task SaveAsync(Category category, CancellationToken cancellationToken)
    {
        var id = ObjectId.Parse(category.Id);
        return _categories.UpdateOneAsync(
            session.ForWrite(),
            document => document.Id == id,
            Builders<CategoryDocument>.Update
                .Set(document => document.Name, ToStored(category.Name))
                .Set(document => document.Description, ToStored(category.Description))
                .Set(document => document.ParentId, ToStored(category.ParentId))
                .Set(document => document.Active, category.Active)
                .Set(document => document.SortOrder, category.SortOrder)
                .Set(document => document.UpdatedAt, time.GetUtcNow().UtcDateTime),
            cancellationToken: cancellationToken);
    }

    public Task DeleteAsync(string id, CancellationToken cancellationToken)
    {
        var categoryId = ObjectId.Parse(id);
        return _categories.DeleteOneAsync(session.ForWrite(), category => category.Id == categoryId, cancellationToken: cancellationToken);
    }

    private static Category ToCategory(CategoryDocument stored) => new(
        stored.Id.ToString(), ToText(stored.Name), ToText(stored.Description), stored.ParentId?.ToString(), stored.Active, stored.SortOrder);

    private static ObjectId? ToStored(string? id) => id is null ? null : ObjectId.Parse(id);

    private static LocalText ToText(IReadOnlyDictionary<string, string> stored) => new(
        stored["en"],
        stored.GetValueOrDefault("hi"),
        stored.GetValueOrDefault("bn"),
        stored.GetValueOrDefault("ta"),
        stored.GetValueOrDefault("te"),
        stored.GetValueOrDefault("mr"));

    private static Dictionary<string, string> ToStored(LocalText text)
    {
        (string Language, string? Text)[] all =
            [("en", text.En), ("hi", text.Hi), ("bn", text.Bn), ("ta", text.Ta), ("te", text.Te), ("mr", text.Mr)];
        return all.Where(entry => entry.Text is not null).ToDictionary(entry => entry.Language, entry => entry.Text!);
    }
}
