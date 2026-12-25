using MongoDB.Bson;

namespace MediCareLocal.Infrastructure.Reviews;

/// <summary>A part of <see cref="ReviewDocument"/>.</summary>
internal sealed record ReviewReplyDocument(string Text, ObjectId By, DateTime At);
