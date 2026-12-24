using System.Text.Json;
using FluentValidation.Results;

namespace MediCareLocal.Application.Results;

public static class ValidationErrors
{
    /// <summary>Turns failed validation into an error with the first problem of each field.</summary>
    public static Error ToError(this ValidationResult result) =>
        new(ErrorCode.ValidationFailed, "One or more fields are not valid.")
        {
            Fields = result.Errors
                .GroupBy(failure => FieldName(failure.PropertyName))
                .ToDictionary(field => field.Key, field => field.First().ErrorMessage),
        };

    /// <summary>The name in the request: <c>Address.PinCode</c> is <c>address.pinCode</c>.</summary>
    public static string FieldName(string propertyName) =>
        string.Join('.', propertyName.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
