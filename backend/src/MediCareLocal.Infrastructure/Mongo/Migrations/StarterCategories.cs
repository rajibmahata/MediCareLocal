using System.Diagnostics;
using MediCareLocal.Application.Transactions;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Mongo.Transactions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MediCareLocal.Infrastructure.Mongo.Migrations;

/// <summary>
/// The categories of doctors that a new database starts with. A migration runs once, so what an
/// admin changes later stays. The Hindi and Bengali texts still need a native reader.
/// </summary>
internal sealed class StarterCategories(TimeProvider time) : IMigration
{
    private static readonly (string Id, Text Name, Text Description)[] Starters =
    [
        ("676a00000000000000000001",
            new("General Physician", "सामान्य चिकित्सक", "সাধারণ চিকিৎসক"),
            new("Fever, cough, cold and general health", "बुखार, खाँसी, सर्दी और सामान्य स्वास्थ्य", "জ্বর, কাশি, সর্দি ও সাধারণ স্বাস্থ্য")),
        ("676a00000000000000000002",
            new("Pediatrician", "बाल रोग विशेषज्ञ", "শিশুরোগ বিশেষজ্ঞ"),
            new("Health and vaccination of children", "बच्चों का स्वास्थ्य और टीकाकरण", "শিশুদের স্বাস্থ্য ও টিকাকরণ")),
        ("676a00000000000000000003",
            new("Cardiologist", "हृदय रोग विशेषज्ञ", "হৃদরোগ বিশেষজ্ঞ"),
            new("Heart and blood pressure", "हृदय और रक्तचाप", "হৃদযন্ত্র ও রক্তচাপ")),
        ("676a00000000000000000004",
            new("Dermatologist", "त्वचा रोग विशेषज्ञ", "চর্মরোগ বিশেষজ্ঞ"),
            new("Skin, hair and nails", "त्वचा, बाल और नाखून", "ত্বক, চুল ও নখ")),
        ("676a00000000000000000005",
            new("Orthopedic Doctor", "हड्डी रोग विशेषज्ञ", "অস্থিরোগ বিশেষজ্ঞ"),
            new("Bones, joints and spine", "हड्डियाँ, जोड़ और रीढ़", "হাড়, অস্থিসন্ধি ও মেরুদণ্ড")),
        ("676a00000000000000000006",
            new("ENT Specialist", "कान, नाक और गला विशेषज्ञ", "নাক, কান ও গলা বিশেষজ্ঞ"),
            new("Ear, nose, throat and hearing", "कान, नाक, गला और सुनने की क्षमता", "কান, নাক, গলা ও শ্রবণশক্তি")),
        ("676a00000000000000000007",
            new("Gynecologist", "स्त्री रोग विशेषज्ञ", "স্ত্রীরোগ বিশেষজ্ঞ"),
            new("Women's health and pregnancy", "महिलाओं का स्वास्थ्य और गर्भावस्था", "মহিলাদের স্বাস্থ্য ও গর্ভাবস্থা")),
        ("676a00000000000000000008",
            new("Dentist", "दंत चिकित्सक", "দন্ত চিকিৎসক"),
            new("Teeth and gums", "दाँत और मसूड़े", "দাঁত ও মাড়ি")),
        ("676a00000000000000000009",
            new("Ophthalmologist", "नेत्र रोग विशेषज्ञ", "চক্ষুরোগ বিশেষজ্ঞ"),
            new("Eyes and vision", "आँखें और दृष्टि", "চোখ ও দৃষ্টিশক্তি")),
        ("676a0000000000000000000a",
            new("Psychiatrist", "मनोरोग विशेषज्ञ", "মনোরোগ বিশেষজ্ঞ"),
            new("Mental health and sleep", "मानसिक स्वास्थ्य और नींद", "মানসিক স্বাস্থ্য ও ঘুম")),
    ];

    public string Id => "2026-12-24-starter-categories";

    public async Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var categories = database.GetCollection<CategoryDocument>(CategoryDocument.Collection);
        var audit = database.GetCollection<AuditLogDocument>(AuditLogDocument.Collection);
        var now = time.GetUtcNow().UtcDateTime;
        var traceId = ActivityTraceId.CreateRandom().ToHexString();

        using var session = await database.Client.StartSessionAsync(cancellationToken: cancellationToken);
        await session.WithTransactionAsync(
            async (handle, cancel) =>
            {
                // The process can have stopped after the commit and before the migration was recorded.
                if (await categories.Find(handle, FilterDefinition<CategoryDocument>.Empty).AnyAsync(cancel))
                {
                    return false;
                }

                await categories.InsertManyAsync(
                    handle,
                    Starters.Select((starter, index) => new CategoryDocument
                    {
                        Id = ObjectId.Parse(starter.Id),
                        Name = starter.Name.ByLanguage,
                        Description = starter.Description.ByLanguage,
                        Active = true,
                        SortOrder = (index + 1) * 10,
                        CreatedAt = now,
                        UpdatedAt = now,
                    }),
                    cancellationToken: cancel);
                await audit.InsertManyAsync(
                    handle,
                    Starters.Select(starter => new AuditLogDocument
                    {
                        ActorType = ActorType.System,
                        ActorId = null,
                        Action = "CATEGORY_CREATED",
                        EntityType = "category",
                        EntityId = ObjectId.Parse(starter.Id),
                        ChangedFields = ["name", "description", "active", "sortOrder"],
                        TraceId = traceId,
                        At = now,
                        CreatedAt = now,
                        UpdatedAt = now,
                    }),
                    cancellationToken: cancel);
                return true;
            },
            cancellationToken: cancellationToken);
    }

    private sealed record Text(string En, string Hi, string Bn)
    {
        public Dictionary<string, string> ByLanguage => new() { ["en"] = En, ["hi"] = Hi, ["bn"] = Bn };
    }
}
