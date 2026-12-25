using System.Text.Json.Serialization;
using MediCareLocal.Api.Auth;
using MediCareLocal.Api.Errors;
using MediCareLocal.Api.Http;
using MediCareLocal.Application.Doctors;
using MediCareLocal.Domain.Doctors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCareLocal.Api.Doctors;

/// <summary>The categories of doctors. Everyone can read them, and admins manage them.</summary>
[ApiController]
[Route("api/v1")]
public sealed class CategoryController : ControllerBase
{
    [HttpGet("categories", Name = "listCategories")]
    [Tags("search")]
    [AllowAnonymous]
    [ProducesResponseType<CategoryResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CategoryResponse[]>> List(
        [FromServices] ICategoryRepository categories, CancellationToken cancellationToken) =>
        Category.VisibleToPublic(await categories.ListAsync(cancellationToken)).Select(CategoryResponse.From).ToArray();

    [HttpGet("admin/categories", Name = "listAllCategories")]
    [Tags("admin")]
    [Authorize(Policies.AdminSettings)]
    [ProducesResponseType<CategoryResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CategoryResponse[]>> ListAll(
        [FromServices] ICategoryRepository categories, CancellationToken cancellationToken) =>
        Category.InTreeOrder(await categories.ListAsync(cancellationToken)).Select(CategoryResponse.From).ToArray();

    [HttpPost("admin/categories", Name = "createCategory")]
    [Tags("admin")]
    [Authorize(Policies.AdminSettings)]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CategoryResponse>> Create(
        CategoryRequest request, [FromServices] CreateCategoryHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request.ToInput(), cancellationToken);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, CategoryResponse.From(result.Value))
            : new ErrorResult(result.Error);
    }

    [HttpPut("admin/categories/{categoryId}", Name = "updateCategory")]
    [Tags("admin")]
    [Authorize(Policies.AdminSettings)]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CategoryResponse>> Update(
        string categoryId, CategoryRequest request, [FromServices] UpdateCategoryHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(categoryId, request.ToInput(), cancellationToken);
        return result.IsSuccess ? CategoryResponse.From(result.Value) : new ErrorResult(result.Error);
    }

    [HttpDelete("admin/categories/{categoryId}", Name = "deleteCategory")]
    [Tags("admin")]
    [Authorize(Policies.AdminSettings)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        string categoryId, [FromServices] DeleteCategoryHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(categoryId, cancellationToken);
        return result.IsSuccess ? NoContent() : new ErrorResult(result.Error);
    }
}

/// <summary>Every field must be sent. Otherwise a forgotten one would move a category or make it visible again.</summary>
public sealed record CategoryRequest(
    LocalTextBody Name,
    LocalTextBody Description,
    [property: JsonRequired] string? ParentId,
    [property: JsonRequired] bool Active,
    [property: JsonRequired] int SortOrder)
{
    internal CategoryInput ToInput() => new(Name.ToText(), Description.ToText(), ParentId, Active, SortOrder);
}

public sealed record CategoryResponse(
    string Id, LocalTextBody Name, LocalTextBody Description, string? ParentId, bool Active, int SortOrder)
{
    internal static CategoryResponse From(Category category) => new(
        category.Id,
        LocalTextBody.From(category.Name),
        LocalTextBody.From(category.Description),
        category.ParentId,
        category.Active,
        category.SortOrder);
}
