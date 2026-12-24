using FluentValidation;

namespace MediCareLocal.Application.Auth;

internal static class EmailRule
{
    private const int Longest = 254;

    public static void MustBeEmail<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Needed.")
            .MaximumLength(Longest).WithMessage("Too long.")
            .Matches(@"\A[^@\s\p{C}]+@[^@\s\p{C}.]+(?:\.[^@\s\p{C}.]+)+\z").WithMessage("An email address.");
}
