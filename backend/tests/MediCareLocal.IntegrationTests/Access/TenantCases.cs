using System.Net.Http.Json;
using System.Security.Cryptography;
using MediCareLocal.Domain;
using MediCareLocal.Domain.Auth;
using MediCareLocal.Domain.Bookings;
using MediCareLocal.Domain.Clinics;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Privacy;
using MediCareLocal.Domain.Schedules;
using MediCareLocal.Infrastructure.Auth;
using MediCareLocal.Infrastructure.Clinics;
using MediCareLocal.Infrastructure.Doctors;
using MediCareLocal.Infrastructure.Privacy;
using MediCareLocal.Infrastructure.Schedules;
using MediCareLocal.IntegrationTests.Bookings;
using MediCareLocal.IntegrationTests.Reviews;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GeoJsonObjectModel;

namespace MediCareLocal.IntegrationTests.Access;

/// <summary>
/// At least one case for every endpoint that reaches the data of one patient, doctor, clinic or login. The test
/// <c>EveryTenantEndpoint_HasATenantCase</c> fails when one is missing. Example:
/// <code>
/// new("cancelSession", StrangerGets.NotFound, async (database, owner, caller) =>
/// {
///     var id = await SaveSession(database, owner);
///     return new TenantAttempt(id, new HttpRequestMessage(HttpMethod.Post, $"/api/v1/sessions/{id}/cancel"));
/// })
/// </code>
/// </summary>
internal static class TenantCases
{
    public static readonly IReadOnlyList<TenantCase> All =
    [
        new("listConsents", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var consent = await SaveConsent(database, owner);

            // The answer has no id, so the version tells whose consent it is.
            return new TenantAttempt(consent.Id.ToString(), new HttpRequestMessage(HttpMethod.Get, "/api/v1/me/consents"), consent.NoticeVersion);
        }),

        // The front desk and the admins have no consent of their own.
        new("setConsent", StrangerGets.NotFound, async (database, owner, caller) =>
        {
            await SaveListing(database, owner);
            await SaveListing(database, caller);
            var consent = await SaveConsent(database, owner);
            var withdrawal = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/me/consents/{consent.Purpose}")
            {
                Content = JsonContent.Create(new { granted = false, noticeVersion = consent.NoticeVersion }),
            };
            return new TenantAttempt(consent.Id.ToString(), withdrawal);
        })
        {
            OnlyRoles = [UserRole.Patient, UserRole.ClinicAdmin, UserRole.Doctor],
        },

        new("getOwnClinic", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var clinic = await SaveClinic(database, owner);
            return new TenantAttempt(owner.ClinicId, new HttpRequestMessage(HttpMethod.Get, "/api/v1/clinic"), clinic.Name);
        }),

        new("updateOwnClinic", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var clinic = await SaveClinic(database, owner);
            var change = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/clinic") { Content = JsonContent.Create(new { serviceRadiusKm = 9 }) };
            return new TenantAttempt(owner.ClinicId, change, clinic.Name);
        }),

        new("resubmitClinic", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var clinic = await SaveClinic(database, owner);
            return new TenantAttempt(owner.ClinicId, new HttpRequestMessage(HttpMethod.Post, "/api/v1/clinic/resubmit"), clinic.Name);
        }),

        new("inviteFrontDesk", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            await SaveClinic(database, owner, ClinicStatus.Active);
            var invitation = new HttpRequestMessage(HttpMethod.Post, "/api/v1/clinic/staff")
            {
                Content = JsonContent.Create(new { email = $"{EntityId.New()}@example.com" }),
            };
            return new TenantAttempt(owner.ClinicId, invitation);
        }),

        new("addDoctor", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            await SaveClinic(database, owner, ClinicStatus.Active);
            var category = await database.GetCollection<BsonDocument>("categories")
                .Find(new BsonDocument("active", true)).FirstAsync(TestContext.Current.CancellationToken);
            var doctor = new HttpRequestMessage(HttpMethod.Post, "/api/v1/clinic/doctors")
            {
                Content = JsonContent.Create(new
                {
                    name = "Dr Sen",
                    email = $"{EntityId.New()}@example.com",
                    categoryId = category["_id"].ToString(),
                    qualification = "MBBS",
                    experienceYears = 5,
                    registrationNumber = EntityId.New(),
                    registrationCouncil = "WBMC",
                }),
            };
            return new TenantAttempt(owner.ClinicId, doctor);
        }),

        new("listClinicDoctors", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var doctor = await SaveDoctor(database, EntityId.New());
            await SaveLink(database, owner.ClinicId, doctor.Id.ToString(), AffiliationStatus.Active);
            return new TenantAttempt(doctor.Id.ToString(), new HttpRequestMessage(HttpMethod.Get, "/api/v1/clinic/doctors"), doctor.Name);
        }),

        new("uploadCertificate", StrangerGets.NotFound, async (database, owner, caller) =>
        {
            await SaveClinic(database, owner, ClinicStatus.Active);
            await SaveClinic(database, caller, ClinicStatus.Active);
            var doctor = await SaveDoctor(database, EntityId.New(), VerificationStatus.Pending);
            await SaveLink(database, owner.ClinicId, doctor.Id.ToString(), AffiliationStatus.Active);
            var upload = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/clinic/doctors/{doctor.Id}/certificate")
            {
                Content = new MultipartFormDataContent { { new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0]), "file", "scan.jpg" } },
            };
            return new TenantAttempt(doctor.Id.ToString(), upload);
        }),

        new("correctRegistration", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var doctor = await SaveDoctor(database, owner.DoctorId);
            var change = new HttpRequestMessage(HttpMethod.Put, "/api/v1/doctor/registration")
            {
                Content = JsonContent.Create(new { name = "Dr Sen", registrationNumber = EntityId.New(), registrationCouncil = "WBMC" }),
            };
            return new TenantAttempt(owner.DoctorId, change, doctor.Name);
        }),

        new("getOwnDoctor", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var doctor = await SaveDoctor(database, owner.DoctorId);
            return new TenantAttempt(owner.DoctorId, new HttpRequestMessage(HttpMethod.Get, "/api/v1/doctor"), doctor.Name);
        }),

        new("updateOwnDoctor", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var doctor = await SaveDoctor(database, owner.DoctorId);
            var change = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/doctor") { Content = JsonContent.Create(new { consultationFee = 500 }) };
            return new TenantAttempt(owner.DoctorId, change, doctor.Name);
        }),

        new("listAffiliations", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            await SaveClinic(database, owner);
            await SaveDoctor(database, owner.DoctorId);
            var link = await SaveLink(database, owner.ClinicId, owner.DoctorId, AffiliationStatus.Active);
            return new TenantAttempt(link, new HttpRequestMessage(HttpMethod.Get, "/api/v1/doctor/affiliations"));
        }),

        new("decideAffiliation", StrangerGets.NotFound, async (database, owner, caller) =>
        {
            await SaveClinic(database, owner);
            await SaveDoctor(database, owner.DoctorId);
            await SaveDoctor(database, caller.DoctorId);
            var link = await SaveLink(database, owner.ClinicId, owner.DoctorId, AffiliationStatus.Requested);
            var decision = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/doctor/affiliations/{link}/decision")
            {
                Content = JsonContent.Create(new { accept = true }),
            };
            return new TenantAttempt(link, decision);
        }),

        new("getWeeklyPattern", StrangerGets.NotFound, async (database, owner, _) =>
        {
            var link = await SaveActiveLink(database, owner);
            return new TenantAttempt(link, new HttpRequestMessage(HttpMethod.Get, $"/api/v1/affiliations/{link}/templates"));
        }),

        new("setWeeklyPattern", StrangerGets.NotFound, async (database, owner, _) =>
        {
            var link = await SaveActiveLink(database, owner);
            var pattern = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/affiliations/{link}/templates")
            {
                Content = JsonContent.Create(new[] { new { weekday = 1, startTime = "18:00", endTime = "21:00", slotMinutes = 15, validFrom = "2026-01-01" } }),
            };
            return new TenantAttempt(link, pattern);
        }),

        new("listDaysOff", StrangerGets.NotFound, async (database, owner, _) =>
        {
            var link = await SaveActiveLink(database, owner);
            return new TenantAttempt(link, new HttpRequestMessage(HttpMethod.Get, $"/api/v1/affiliations/{link}/days-off"));
        }),

        new("addDayOff", StrangerGets.NotFound, async (database, owner, _) =>
        {
            var link = await SaveActiveLink(database, owner);
            return new TenantAttempt(link, new HttpRequestMessage(HttpMethod.Put, $"/api/v1/affiliations/{link}/days-off/{Tomorrow}"));
        }),

        new("removeDayOff", StrangerGets.NotFound, async (database, owner, _) =>
        {
            var link = await SaveActiveLink(database, owner);
            await database.GetCollection<DayOffDocument>(DayOffDocument.Collection).InsertOneAsync(
                new DayOffDocument
                {
                    Id = ObjectId.Parse(EntityId.New()),
                    AffiliationId = ObjectId.Parse(link),
                    ClinicId = ObjectId.Parse(owner.ClinicId),
                    DoctorId = ObjectId.Parse(owner.DoctorId),
                    Date = Tomorrow,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                },
                cancellationToken: TestContext.Current.CancellationToken);
            return new TenantAttempt(link, new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/affiliations/{link}/days-off/{Tomorrow}"));
        }),

        new("listSessions", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            var session = await SaveSession(database, owner);
            return new TenantAttempt(session.Id.ToString(), new HttpRequestMessage(HttpMethod.Get, $"/api/v1/sessions?from={Tomorrow}&to={Tomorrow}"));
        }),

        new("createSession", StrangerGets.NotFound, async (database, owner, _) =>
        {
            var link = await SaveActiveLink(database, owner);
            var start = IndiaTime.ToUtc(ScheduleText.ToDate(Tomorrow), new TimeOnly(10, 0));
            var session = new HttpRequestMessage(HttpMethod.Post, "/api/v1/sessions")
            {
                Content = JsonContent.Create(new { affiliationId = link, startAt = start, endAt = start.AddHours(1), mode = "SLOT", slotMinutes = 15 }),
            };
            return new TenantAttempt(link, session);
        }),

        new("listMyBookings", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            await SaveClinic(database, owner);
            await SaveDoctor(database, owner.DoctorId);
            var booking = await BookingData.SaveBooking(database, owner);
            return new TenantAttempt(booking.Id.ToString(), new HttpRequestMessage(HttpMethod.Get, "/api/v1/bookings"));
        }),

        // The hold token is the proof for the slot, so the booking belongs to the patient who sends it.
        new("confirmBooking", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            await SaveActiveLink(database, owner);
            await BookingData.SavePatient(database, owner.PatientId);
            var (slotId, token) = await BookingData.SaveHeldSlot(database, owner);
            var confirm = new HttpRequestMessage(HttpMethod.Post, "/api/v1/bookings")
            {
                Content = JsonContent.Create(new { slotId, holdToken = token, bookingFor = "SELF" }),
            };
            confirm.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
            return new TenantAttempt(owner.PatientId, confirm);
        }),

        new("getBookingByLink", StrangerGets.NotFound, async (database, owner, _) =>
        {
            await SaveActiveLink(database, owner);
            var booking = await BookingData.SaveBooking(database, owner);
            var open = new HttpRequestMessage(HttpMethod.Get, "/api/v1/bookings/by-link");
            open.Headers.Add("X-Booking-Link", BookingData.LinkTokenOf(booking.Id.ToString()));
            return new TenantAttempt(booking.Id.ToString(), open);
        }),

        new("cancelBooking", StrangerGets.NotFound, async (database, owner, _) =>
        {
            await SaveActiveLink(database, owner);
            var booking = await BookingData.SaveBooking(database, owner);
            return new TenantAttempt(booking.Id.ToString(), new HttpRequestMessage(HttpMethod.Post, $"/api/v1/bookings/{booking.Id}/cancel"));
        }),

        new("rescheduleBooking", StrangerGets.NotFound, async (database, owner, caller) =>
        {
            await SaveActiveLink(database, owner);
            await BookingData.SavePatient(database, caller.PatientId);
            var booking = await BookingData.SaveBooking(database, owner);
            var (slotId, token) = await BookingData.SaveHeldSlot(database, owner);
            var reschedule = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/bookings/{booking.Id}/reschedule")
            {
                Content = JsonContent.Create(new { slotId, holdToken = token }),
            };
            reschedule.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
            return new TenantAttempt(booking.Id.ToString(), reschedule);
        }),

        new("previewSessionChange", StrangerGets.NotFound, async (database, owner, _) =>
        {
            var session = await SaveSession(database, owner, SessionStatus.Open);
            return new TenantAttempt(session.Id.ToString(), new HttpRequestMessage(HttpMethod.Get, $"/api/v1/sessions/{session.Id}/change-preview"));
        }),

        new("cancelSession", StrangerGets.NotFound, async (database, owner, _) =>
        {
            var session = await SaveSession(database, owner, SessionStatus.Open);
            return new TenantAttempt(session.Id.ToString(), new HttpRequestMessage(HttpMethod.Post, $"/api/v1/sessions/{session.Id}/cancel"));
        }),

        new("getQueue", StrangerGets.NotFound, async (database, owner, _) =>
        {
            var session = await SaveSession(database, owner);
            var booking = await BookingData.SaveBooking(database, owner, session.StartAt, sessionId: session.Id.ToString());
            var queue = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/sessions/{session.Id}/queue");
            return new TenantAttempt(session.Id.ToString(), queue, booking.Id.ToString());
        }),

        new("changeBookingStatus", StrangerGets.NotFound, async (database, owner, _) =>
        {
            var booking = await BookingData.SaveBooking(database, owner, DateTime.UtcNow);
            var arrival = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/bookings/{booking.Id}/status")
            {
                Content = JsonContent.Create(new { status = "WAITING" }),
            };
            return new TenantAttempt(booking.Id.ToString(), arrival);
        }),

        new("submitReview", StrangerGets.NotFound, async (database, owner, caller) =>
        {
            await SaveActiveLink(database, owner);
            await BookingData.SavePatient(database, owner.PatientId);
            await SaveConsent(database, owner, ConsentPurposes.PublicReview);
            if (caller.PatientId != owner.PatientId)
            {
                await BookingData.SavePatient(database, caller.PatientId);
                await SaveConsent(database, caller, ConsentPurposes.PublicReview);
            }

            var booking = await BookingData.SaveBooking(database, owner, DateTime.UtcNow, BookingStatus.Done);
            var review = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/bookings/{booking.Id}/review") { Content = JsonContent.Create(new { rating = 5 }) };
            return new TenantAttempt(booking.Id.ToString(), review);
        }),

        new("listOwnReviews", StrangerGets.OnlyTheirOwn, async (database, owner, _) =>
        {
            await SaveActiveLink(database, owner);
            var text = $"Text {EntityId.New()}";
            var review = await ReviewData.Save(database, owner, text: text);
            return new TenantAttempt(review.Id.ToString(), new HttpRequestMessage(HttpMethod.Get, "/api/v1/reviews"), text);
        }),

        new("replyToReview", StrangerGets.NotFound, async (database, owner, _) =>
        {
            await SaveActiveLink(database, owner);
            var review = await ReviewData.Save(database, owner);
            var reply = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/reviews/{review.Id}/reply") { Content = JsonContent.Create(new { text = "Thank you" }) };
            return new TenantAttempt(review.Id.ToString(), reply);
        }),

        new("setReviewVisibility", StrangerGets.NotFound, async (database, owner, _) =>
        {
            await SaveActiveLink(database, owner);
            var review = await ReviewData.Save(database, owner);
            var hide = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/reviews/{review.Id}/visibility") { Content = JsonContent.Create(new { visible = false }) };
            return new TenantAttempt(review.Id.ToString(), hide);
        }),
    ];

    /// <summary>Endpoints that need no case, each with the reason. Keep it short: every line is a place that nobody checks.</summary>
    public static readonly IReadOnlyDictionary<string, string> Exempt = new Dictionary<string, string>
    {
        ["logout"] = "It ends the session of the cookie, and names or returns no record.",
    };

    /// <summary>In India, as text.</summary>
    private static string Tomorrow => ScheduleText.Of(IndiaTime.DateOf(DateTime.UtcNow).AddDays(1));

    /// <summary>A verified doctor who works at an active clinic, so that patients can book.</summary>
    internal static async Task<string> SaveActiveLink(IMongoDatabase database, TenantOwner owner)
    {
        await SaveClinic(database, owner, ClinicStatus.Active);
        await SaveDoctor(database, owner.DoctorId);

        // Two patients share the doctor and the clinic, and there is one link for a pair.
        var (clinic, doctor) = (ObjectId.Parse(owner.ClinicId), ObjectId.Parse(owner.DoctorId));
        var there = await database.GetCollection<AffiliationDocument>(AffiliationDocument.Collection)
            .Find(link => link.ClinicId == clinic && link.DoctorId == doctor)
            .FirstOrDefaultAsync(TestContext.Current.CancellationToken);
        return there?.Id.ToString() ?? await SaveLink(database, owner.ClinicId, owner.DoctorId, AffiliationStatus.Active);
    }

    private static async Task<SessionDocument> SaveSession(
        IMongoDatabase database, TenantOwner owner, SessionStatus status = SessionStatus.Cancelled)
    {
        // An open one has a time of its own, because a doctor has one session at a time.
        var start = IndiaTime.ToUtc(ScheduleText.ToDate(Tomorrow), new TimeOnly(18, 0));
        if (status == SessionStatus.Open)
        {
            start = start.AddMilliseconds(RandomNumberGenerator.GetInt32(3_600_000));
        }

        var session = new SessionDocument
        {
            Id = ObjectId.Parse(EntityId.New()),
            AffiliationId = ObjectId.Parse(EntityId.New()),
            ClinicId = ObjectId.Parse(owner.ClinicId),
            DoctorId = ObjectId.Parse(owner.DoctorId),
            ServiceDate = Tomorrow,
            StartAt = start,
            EndAt = start.AddHours(3),
            Mode = SessionMode.Slot,
            SlotMinutes = 15,
            FromPattern = false,
            Status = status,
            CancelReason = status == SessionStatus.Cancelled ? CancelReason.ByHand : null,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        await database.GetCollection<SessionDocument>(SessionDocument.Collection)
            .InsertOneAsync(session, cancellationToken: TestContext.Current.CancellationToken);
        return session;
    }

    internal static async Task<ConsentDocument> SaveConsent(IMongoDatabase database, TenantOwner owner, string? purpose = null)
    {
        var isPatient = owner.Role == UserRole.Patient;
        var now = DateTime.UtcNow;
        var consent = new ConsentDocument
        {
            Id = ObjectId.Parse(EntityId.New()),
            SubjectType = isPatient ? ConsentSubject.Patient : ConsentSubject.Staff,
            SubjectId = ObjectId.Parse(owner.UserId),
            Purpose = purpose ?? (isPatient ? ConsentPurposes.WhatsappMessages : ConsentPurposes.StaffAccount),
            NoticeVersion = $"version-{EntityId.New()}",
            Locale = Locale.En,
            GrantedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };
        await database.GetCollection<ConsentDocument>(ConsentDocument.Collection)
            .InsertOneAsync(consent, cancellationToken: TestContext.Current.CancellationToken);
        return consent;
    }

    /// <summary>The login of a clinic admin or a doctor, with the clinic or the doctor that patients find.</summary>
    private static async Task SaveListing(IMongoDatabase database, TenantOwner owner)
    {
        if (owner.Role is not (UserRole.ClinicAdmin or UserRole.Doctor))
        {
            return;
        }

        var isDoctor = owner.Role == UserRole.Doctor;
        if (isDoctor)
        {
            await SaveDoctor(database, owner.DoctorId);
        }
        else
        {
            await SaveClinic(database, owner);
        }

        var staff = database.GetCollection<StaffUserDocument>(StaffUserDocument.Collection);
        var id = ObjectId.Parse(owner.StaffUserId);
        if (!await staff.Find(user => user.Id == id).AnyAsync(TestContext.Current.CancellationToken))
        {
            await staff.InsertOneAsync(
                new StaffUserDocument
                {
                    Id = id,
                    Email = $"{owner.StaffUserId}@example.com",
                    Role = owner.Role,
                    ClinicId = isDoctor ? null : ObjectId.Parse(owner.ClinicId),
                    DoctorId = isDoctor ? ObjectId.Parse(owner.DoctorId) : null,
                    Permissions = [],
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                },
                cancellationToken: TestContext.Current.CancellationToken);
        }
    }

    private static async Task<ClinicDocument> SaveClinic(
        IMongoDatabase database, TenantOwner owner, ClinicStatus status = ClinicStatus.Rejected)
    {
        var clinics = database.GetCollection<ClinicDocument>(ClinicDocument.Collection);
        var id = ObjectId.Parse(owner.ClinicId);
        if (await clinics.Find(stored => stored.Id == id).FirstOrDefaultAsync(TestContext.Current.CancellationToken) is { } there)
        {
            return there;
        }

        var name = $"Clinic {EntityId.New()}";
        var clinic = new ClinicDocument
        {
            Id = id,
            Name = name,
            Slug = name,
            Email = $"{owner.ClinicId}@example.com",
            Phone = "+916000000001",
            Address = new ClinicAddress("1 Example Road", null, "Kolkata", "Kolkata", "West Bengal"),
            PinCode = "700091",
            Location = GeoJson.Point(GeoJson.Geographic(88.41, 22.58)),
            ServiceRadiusKm = 5,
            OpeningHours = [],
            Languages = [],
            Facilities = [],
            Status = status,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        await clinics.InsertOneAsync(clinic, cancellationToken: TestContext.Current.CancellationToken);
        return clinic;
    }

    private static async Task<DoctorDocument> SaveDoctor(
        IMongoDatabase database, string doctorId, VerificationStatus status = VerificationStatus.Verified)
    {
        var doctors = database.GetCollection<DoctorDocument>(DoctorDocument.Collection);
        var id = ObjectId.Parse(doctorId);
        if (await doctors.Find(stored => stored.Id == id).FirstOrDefaultAsync(TestContext.Current.CancellationToken) is { } there)
        {
            return there;
        }

        var unique = EntityId.New();
        var doctor = new DoctorDocument
        {
            Id = id,
            Name = $"Doctor {unique}",
            Slug = unique,
            CategoryId = ObjectId.Parse(EntityId.New()),
            Qualification = "MBBS",
            ExperienceYears = 5,
            RegistrationNumber = unique,
            RegistrationCouncil = "WBMC",
            RegistrationKey = unique,
            Education = [],
            Awards = [],
            Links = [],
            Languages = [],
            VerificationStatus = status,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        await doctors.InsertOneAsync(doctor, cancellationToken: TestContext.Current.CancellationToken);
        return doctor;
    }

    private static async Task<string> SaveLink(IMongoDatabase database, string clinicId, string doctorId, AffiliationStatus status)
    {
        var id = EntityId.New();
        await database.GetCollection<AffiliationDocument>(AffiliationDocument.Collection).InsertOneAsync(
            new AffiliationDocument
            {
                Id = ObjectId.Parse(id),
                ClinicId = ObjectId.Parse(clinicId),
                DoctorId = ObjectId.Parse(doctorId),
                Status = status,
                RequestedBy = ObjectId.Parse(EntityId.New()),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            },
            cancellationToken: TestContext.Current.CancellationToken);
        return id;
    }
}
