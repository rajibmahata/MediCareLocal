using System.Security.Cryptography;
using System.Text;
using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Privacy;
using MediCareLocal.Domain.Doctors;
using MediCareLocal.Domain.Privacy;

namespace MediCareLocal.Application.Doctors;

/// <param name="Doctor">What the clinic or the doctor typed.</param>
/// <param name="HasAccepted">The doctor opened the invitation and gave the consent. Without it there is no approval.</param>
/// <param name="Certificate">Empty when there is none, or when it waits for its deletion.</param>
/// <param name="SameNumber">Other doctors with the same registration number at any council.</param>
/// <param name="Version">See <see cref="VersionOf"/>.</param>
public sealed record DoctorReview(
    Doctor Doctor, bool HasAccepted, Certificate? Certificate, IReadOnlyList<Doctor> SameNumber, string Version)
{
    /// <summary>
    /// Changes with everything that an admin compares. The approval names it, so a number or a certificate that
    /// was changed after the admin looked is never approved.
    /// </summary>
    internal static string VersionOf(Doctor doctor, Certificate? certificate)
    {
        var (name, registration) = (doctor.Identity.Name, doctor.Identity.Registration);
        var seen = string.Join('\n', name, registration.Number, registration.Council, certificate?.Id);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(seen)));
    }
}

/// <summary>Shows an admin a doctor who waits for a decision. The certificate itself has an endpoint of its own.</summary>
public sealed class ReviewDoctorHandler(
    IDoctorRepository doctors, ICertificateRepository certificates, IStaffUserRepository staff, IConsentLookup consents, TimeProvider time)
{
    public async Task<DoctorReview?> HandleAsync(string doctorId, CancellationToken cancellationToken)
    {
        if (await doctors.ReadAsync(doctorId, cancellationToken) is not { } doctor)
        {
            return null;
        }

        var stored = await certificates.ReadAsync(doctor.Id, cancellationToken);
        var certificate = stored?.IsThere(time.GetUtcNow().UtcDateTime) == true ? stored : null;
        var login = await staff.ReadAcceptedDoctorAsync(doctor.Id, cancellationToken);
        var hasAccepted = login is not null
            && await consents.IsGrantedAsync(ConsentSubject.Staff, login.Id, ConsentPurposes.StaffAccount, cancellationToken);
        return new DoctorReview(
            doctor,
            hasAccepted,
            certificate,
            await doctors.ReadWithSameNumberAsync(doctor, cancellationToken),
            DoctorReview.VersionOf(doctor, certificate));
    }
}
