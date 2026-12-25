using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using MediCareLocal.Api.Http;
using MediCareLocal.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace MediCareLocal.Api.Contract;

/// <summary>Describes the running API as OpenAPI, so that tests can compare it with docs/api/openapi.yaml.</summary>
internal static class ApiDescription
{
    public static IServiceCollection AddApiDescription(this IServiceCollection services)
    {
        // The contract has plain numbers. By default .NET also reads "5" as 5, and describes it that way.
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
        services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict);

        // An attribute on a list does not reach its items, so the languages are written like this everywhere.
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new LowerCaseEnum<Locale>()));
        services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new LowerCaseEnum<Locale>()));

        return services.AddOpenApi(options => options
            .AddOperationTransformer((operation, context, _) =>
            {
                operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
                operation.Extensions["x-policy"] = new JsonNodeExtension(
                    JsonValue.Create(Policy(context.Description.ActionDescriptor.EndpointMetadata)));
                return Task.CompletedTask;
            })
            .AddSchemaTransformer((schema, context, _) =>
            {
                if (AllowedValues(context) is { } allowed)
                {
                    schema.Enum = [.. allowed.Values.OfType<string>().Select(value => JsonValue.Create(value)!)];
                }

                return Task.CompletedTask;
            }));
    }

    // .NET checks [AllowedValues] on a request, but does not describe it.
    private static AllowedValuesAttribute? AllowedValues(OpenApiSchemaTransformerContext context)
    {
        var place = context.JsonPropertyInfo is { } property
            ? property.AttributeProvider
            : (context.ParameterDescription?.ParameterDescriptor as ControllerParameterDescriptor)?.ParameterInfo;
        return place?.GetCustomAttributes(typeof(AllowedValuesAttribute), inherit: true).Cast<AllowedValuesAttribute>().SingleOrDefault();
    }

    // "none" is never in the contract, so an endpoint where the policy was forgotten fails the check.
    private static string Policy(IList<object> metadata)
    {
        if (metadata.OfType<IAllowAnonymous>().Any())
        {
            return "public";
        }

        var policies = metadata.OfType<IAuthorizeData>().Select(a => a.Policy ?? "unnamed").Distinct().ToArray();
        return policies.Length == 0 ? "none" : string.Join(" + ", policies);
    }
}
