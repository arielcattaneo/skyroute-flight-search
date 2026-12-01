using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace SkyRoute.Api.OpenApi;

/// <summary>
/// Marks a query parameter as required in the OpenAPI document when its
/// property carries <see cref="System.ComponentModel.DataAnnotations.RequiredAttribute"/>.
/// </summary>
/// <remarks>
/// ApiExplorer only flags properties with <c>[BindRequired]</c> as required,
/// and <c>[BindRequired]</c> reports an unparsable value twice, as invalid and
/// as missing. The request models use <c>[Required]</c> instead, and this
/// transformer keeps the document truthful about it.
/// </remarks>
internal sealed class RequiredParametersTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        var required = context.Description.ParameterDescriptions
            .Where(parameter => parameter.ModelMetadata is { IsRequired: true })
            .Select(parameter => parameter.Name)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
        {
            if (parameter.Name is { } name && required.Contains(name))
            {
                parameter.Required = true;
            }
        }

        return Task.CompletedTask;
    }
}
