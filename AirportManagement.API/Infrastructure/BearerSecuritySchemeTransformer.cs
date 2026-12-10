using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace AirportManagement.API.Infrastructure;

/// <summary>
/// OpenAPI belgesine "Bearer (JWT)" güvenlik şemasını ekler.
/// Böylece Swagger ekranında "Authorize" düğmesi çıkar: login ile alınan token
/// buraya yapıştırılarak yetki gerektiren uç noktalar test edilebilir.
/// </summary>
public sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            ["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "POST /api/auth/login ile alınan accessToken değerini girin."
            }
        };

        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });

        return Task.CompletedTask;
    }
}
