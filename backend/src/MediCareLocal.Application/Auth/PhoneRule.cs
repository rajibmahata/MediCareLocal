using FluentValidation;

namespace MediCareLocal.Application.Auth;

internal static class PhoneRule
{
    public static void MustBeIndianMobile<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.NotNull().Matches(@"\A\+91[6-9][0-9]{9}\z").WithMessage("An Indian mobile number, as +91 and 10 digits.");
}
