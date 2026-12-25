using System.Globalization;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Schedules;
using MediCareLocal.Infrastructure.Search;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MediCareLocal.IntegrationTests.Search;

/// <summary>Saves clinics, doctors and free times for the tests of the public pages. All places are invented.</summary>
internal sealed class SearchData(IMongoDatabase database)
{
    public const string Pin = "700091";

    // The centre of the PIN code. One kilometre to the north is this many degrees.
    private const double Latitude = 22.5;
    private const double Longitude = 88.4;
    private const double DegreesPerKm = 1 / 111.195;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static string At(double km) => string.Create(
        CultureInfo.InvariantCulture, $"lat={Latitude + (km * DegreesPerKm)}&lng={Longitude}");

    public Task SaveArea(string pinCode, string name, double? km) => Save(PinCodeDocument.Collection, new PinCodeDocument
    {
        Id = NewId(),
        PinCode = pinCode,
        Area = name,
        District = "Example District",
        State = "West Bengal",
        Location = km is { } distance ? Point(distance) : null,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow,
    });

    public async Task<ObjectId> SaveClinic(
        string name, double km, string pinCode = Pin, double radiusKm = 4.9, ClinicStatus status = ClinicStatus.Active)
    {
        var clinic = Clinic(name, km, pinCode, radiusKm, status);
        await Save(ClinicDocument.Collection, clinic);
        return clinic.Id;
    }

    public async Task<ObjectId> SaveCategory(string name, int sortOrder, bool active = true, ObjectId? parentId = null)
    {
        var id = NewId();
        await Save(CategoryDocument.Collection, new CategoryDocument
        {
            Id = id,
            Name = new Dictionary<string, string> { ["en"] = name },
            Description = new Dictionary<string, string> { ["en"] = name },
            ParentId = parentId,
            Active = active,
            SortOrder = sortOrder,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        return id;
    }

    public async Task<ObjectId> SaveDoctor(
        ObjectId clinicId,
        ObjectId categoryId,
        VerificationStatus status = VerificationStatus.Verified,
        AffiliationStatus link = AffiliationStatus.Active,
        string name = "Dr Asha Sen",
        int? fee = null,
        int ratingSum = 0,
        int ratingCount = 0,
        bool contactPublic = false)
    {
        var id = NewId();
        await Save(DoctorDocument.Collection, new DoctorDocument
        {
            Id = id,
            Name = name,
            Slug = $"dr-{id}",
            CategoryId = categoryId,
            Qualification = "MBBS",
            ExperienceYears = 5,
            RegistrationNumber = id.ToString(),
            RegistrationCouncil = "WBMC",
            RegistrationKey = $"WBMC:{id}",
            ContactNumber = "+916000000009",
            ContactPublic = contactPublic,
            ConsultationFee = fee,
            Education = [],
            Awards = [],
            Links = [],
            Languages = ["Bengali"],
            VerificationStatus = status,
            RatingSum = ratingSum,
            RatingCount = ratingCount,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        await SaveLink(clinicId, id, link);
        return id;
    }

    public Task SaveLink(ObjectId clinicId, ObjectId doctorId, AffiliationStatus status = AffiliationStatus.Active) =>
        Save(AffiliationDocument.Collection, new AffiliationDocument
        {
            Id = NewId(),
            ClinicId = clinicId,
            DoctorId = doctorId,
            Status = status,
            RequestedBy = NewId(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });

    public async Task<ObjectId> SaveSlot(
        ObjectId clinicId, ObjectId doctorId, DateTime startAt, SlotStatus status = SlotStatus.Open, DateTime? holdExpiresAt = null)
    {
        var id = NewId();
        await Save(SlotDocument.Collection, new SlotDocument
        {
            Id = id,
            SessionId = NewId(),
            ClinicId = clinicId,
            DoctorId = doctorId,
            ServiceDate = ScheduleText.Of(IndiaTime.DateOf(startAt)),
            StartAt = startAt,
            EndAt = startAt.AddMinutes(10),
            Status = status,
            HoldTokenHash = status == SlotStatus.Held ? "hash" : null,
            HoldExpiresAt = holdExpiresAt,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        });
        return id;
    }

    /// <summary>Clinics of a neighbour PIN code without doctors, all closer than one kilometre.</summary>
    public Task SaveManyClinics(int count) => database.GetCollection<ClinicDocument>(ClinicDocument.Collection).InsertManyAsync(
        Enumerable.Range(0, count).Select(i => Clinic($"Empty {i}", (double)i / count, "700050", 4.9, ClinicStatus.Active)),
        cancellationToken: Cancel);

    private static ClinicDocument Clinic(string name, double km, string pinCode, double radiusKm, ClinicStatus status)
    {
        var id = NewId();
        return new ClinicDocument
        {
            Id = id,
            Name = name,
            Slug = $"clinic-{id}",
            Email = "clinic@example.com",
            Phone = "+916000000001",
            Address = new ClinicAddress("1 Example Road", null, "Kolkata", "Kolkata", "West Bengal"),
            PinCode = pinCode,
            Location = Point(km),
            ServiceRadiusKm = radiusKm,
            OpeningHours = [new OpeningHoursPart(1, "09:30", "18:00")],
            Languages = [],
            Facilities = [],
            Status = status,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
    }

    private static GeoJsonPoint<GeoJson2DGeographicCoordinates> Point(double km) =>
        GeoJson.Point(GeoJson.Geographic(Longitude, Latitude + (km * DegreesPerKm)));

    private static ObjectId NewId() => ObjectId.Parse(EntityId.New());

    private Task Save<T>(string collection, T document) =>
        database.GetCollection<T>(collection).InsertOneAsync(document, cancellationToken: Cancel);
}
