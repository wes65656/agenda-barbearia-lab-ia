using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace AgendaBarbearia.Web.OpenApi;

internal sealed class AntiforgeryHeaderOperationFilter(IOptions<AntiforgeryOptions> options) : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.ApiDescription.HttpMethod is not ("POST" or "PUT" or "PATCH" or "DELETE"))
        {
            return;
        }

        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = options.Value.HeaderName,
            In = ParameterLocation.Header,
            Required = true,
            Description = "Use o requestToken de GET /api/auth/antiforgery. Depois do login, obtenha um novo token.",
            Schema = new OpenApiSchema { Type = JsonSchemaType.String }
        });
    }
}
