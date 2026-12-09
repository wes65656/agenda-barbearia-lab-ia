using Microsoft.OpenApi;

namespace AgendaBarbearia.Web.OpenApi;

internal static class SwaggerConfiguration
{
    private const string DocumentName = "v1";
    private const string ApiTitle = "Agenda Barbearia API";

    public static void AddBarbeariaSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc(DocumentName, new OpenApiInfo { Title = ApiTitle, Version = DocumentName });
            options.DocInclusionPredicate((_, endpoint) =>
                endpoint.RelativePath?.StartsWith("api/", StringComparison.Ordinal) == true);
            options.OperationFilter<AntiforgeryHeaderOperationFilter>();
        });
    }

    public static void MapBarbeariaSwagger(this WebApplication app)
    {
        app.MapSwagger();
        app.UseSwaggerUI(options => options.SwaggerEndpoint($"./{DocumentName}/swagger.json", ApiTitle));
    }
}
