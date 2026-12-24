using MediCareLocal.Application.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MediCareLocal.Api.Errors;

internal static class ErrorSetup
{
    public static IServiceCollection AddErrors(this IServiceCollection services) =>
        services
            .AddExceptionHandler<UnexpectedErrorHandler>()
            .PostConfigure<ApiBehaviorOptions>(options =>
            {
                // MVC has an error shape of its own. Without it, UseErrors writes ours.
                options.SuppressMapClientErrors = true;
                options.InvalidModelStateResponseFactory = context => InvalidRequest(context.ModelState);
            });

    public static void UseErrors(this WebApplication app)
    {
        app.UseExceptionHandler(_ => { });
        app.UseStatusCodePages(context =>
        {
            var status = context.HttpContext.Response.StatusCode;
            return ErrorResponse.WriteAsync(context.HttpContext, ErrorStatus.ToError(status), status);
        });
    }

    private static ErrorResult InvalidRequest(ModelStateDictionary model)
    {
        var invalid = model.Where(field => field.Value!.Errors.Count > 0).ToList();

        // The JSON reader reports a path such as $.phone, or no name when there is no body at all.
        // Its texts name our classes, so they are not passed on.
        if (invalid.Exists(field => field.Key.Length == 0 || field.Key.StartsWith('$')))
        {
            return new ErrorResult(ErrorStatus.ToError(StatusCodes.Status400BadRequest), StatusCodes.Status400BadRequest);
        }

        return new ErrorResult(new Error(ErrorCode.ValidationFailed, "One or more fields are not valid.")
        {
            Fields = invalid
                .GroupBy(field => ValidationErrors.FieldName(field.Key))
                .ToDictionary(field => field.Key, field => field.First().Value!.Errors[0].ErrorMessage),
        });
    }
}
