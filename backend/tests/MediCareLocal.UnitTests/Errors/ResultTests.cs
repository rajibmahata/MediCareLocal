using FluentValidation;
using MediCareLocal.Application.Results;

namespace MediCareLocal.UnitTests.Errors;

public sealed class ResultTests
{
    [Fact]
    public void Value_OfAFailedResult_Throws()
    {
        Result<int> result = new Error(ErrorCode.NotFound, "Not found.");

        Assert.False(result.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void ToError_NamesFieldsAsInTheRequest()
    {
        var validator = new InlineValidator<Clinic>();
        validator.RuleFor(clinic => clinic.Address.PinCode).NotEmpty().WithMessage("Needed").Length(6).WithMessage("Six digits");

        var error = validator.Validate(new Clinic(new Address(""))).ToError();

        Assert.Equal(ErrorCode.ValidationFailed, error.Code);
        Assert.Equal(new Dictionary<string, string> { ["address.pinCode"] = "Needed" }, error.Fields);
    }

    private sealed record Clinic(Address Address);

    private sealed record Address(string PinCode);
}
