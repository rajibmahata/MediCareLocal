using System.Linq.Expressions;
using MediCareLocal.Application.Access;
using MediCareLocal.Application.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Access;

/// <summary>
/// The fields that say who owns a record. In the collection of the clinics themselves, the field of the
/// clinic is the id. An owner that is not named here reaches nothing in the collection.
/// </summary>
internal sealed class TenantFields<TDocument>
{
    public Expression<Func<TDocument, ObjectId?>>? Patient { get; init; }

    public Expression<Func<TDocument, ObjectId?>>? Doctor { get; init; }

    public Expression<Func<TDocument, ObjectId?>>? Clinic { get; init; }
}

/// <summary>
/// Limits a query to the records of the patient, doctor or clinic that calls. A repository adds it to every
/// read, update and delete that serves such a caller, in the same query as the id. So the record of someone
/// else is simply not found, and the use case answers <c>NOT_FOUND</c>. Never use it with an upsert: there,
/// "not found" means "create". Records of one login, such as a support ticket, use <see cref="ICaller.Actor"/>.
/// </summary>
internal sealed class TenantFilter(ICaller caller)
{
    /// <summary>False for admins and the worker, whose filter is empty. Ask this before a query that has no id.</summary>
    public bool HasOwner => caller.Tenant.Type != TenantType.Platform;

    public FilterDefinition<TDocument> Of<TDocument>(TenantFields<TDocument> fields)
    {
        var tenant = caller.Tenant;
        return tenant.Type switch
        {
            TenantType.Platform => Builders<TDocument>.Filter.Empty,
            TenantType.Patient => OwnedBy(fields.Patient, tenant),
            TenantType.Doctor => OwnedBy(fields.Doctor, tenant),
            TenantType.Clinic => OwnedBy(fields.Clinic, tenant),
            _ => Nothing<TDocument>(),
        };
    }

    private static FilterDefinition<TDocument> OwnedBy<TDocument>(Expression<Func<TDocument, ObjectId?>>? field, Tenant tenant) =>
        field is null ? Nothing<TDocument>() : Builders<TDocument>.Filter.Eq(field, ObjectId.Parse(tenant.Id));

    private static FilterDefinition<TDocument> Nothing<TDocument>() =>
        Builders<TDocument>.Filter.In("_id", Array.Empty<ObjectId>());
}
