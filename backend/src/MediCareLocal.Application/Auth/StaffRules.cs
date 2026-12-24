using FluentValidation;

namespace MediCareLocal.Application.Auth;

internal static class StaffRules
{
    private const int ShortestPassword = 12;

    // Far above any real password. It keeps a huge text away from the slow hash.
    private const int LongestPassword = 200;

    /// <summary>The password of a login. A wrong length is a wrong password, and not a problem of the field.</summary>
    public static void MustBeGiven<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Needed.")
            .MaximumLength(LongestPassword).WithMessage("Too long.");

    public static void MustBeNewPassword<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Needed.")
            .Length(ShortestPassword, LongestPassword).WithMessage($"{ShortestPassword} to {LongestPassword} characters.");

    public static void MustBeTotpCode<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Matches(@"\A[0-9]{6}\z").WithMessage("Six digits.");
}

internal static class StaffSecrets
{
    public const string Totp = "staff.totp";
    public const string Link = "staff.link";
    public const string ResetEmail = "staff.resetEmail";
    public const string SubmittedClinic = "staff.submittedClinic";
    public const string InvitedEmail = "staff.invitedEmail";
}
