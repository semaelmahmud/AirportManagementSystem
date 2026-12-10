using AirportManagement.API;
using AirportManagement.API.Infrastructure;
using AirportManagement.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;

var builder = WebApplication.CreateBuilder(args);

// =====================================================================
// 1) SERVİSLER (Dependency Injection) — kurulumun tamamı ApiComposition'da
//    (aynı kurulum, web sitesiyle birleşik barındırmada da kullanılır)
// =====================================================================
builder.Services.AddAirportApiServices(builder.Configuration);

// CORS: web sitesi tarayıcıdan herkese açık uç noktaları (havalimanı arama, kurlar) çağırır
builder.Services.AddCors(o => o.AddPolicy("web", p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["https://localhost:7002", "http://localhost:5002"])
    .WithMethods("GET").AllowAnyHeader()));

builder.Services.AddControllers().AddAirportApiControllers();

// Kimlik doğrulama: JWT Bearer
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddAirportJwt(builder.Configuration);
builder.Services.AddAuthorization();

// OpenAPI (Swagger) + JWT "Authorize" düğmesi
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

var app = builder.Build();

// =====================================================================
// 2) VERİTABANI: migration + başlangıç verisi
// =====================================================================
if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
    await app.Services.InitializeDatabaseAsync();

// =====================================================================
// 3) HTTP İSTEK HATTI (sıra önemlidir)
// =====================================================================
app.UseAirportApiErrorsAndCulture(app.Configuration);   // merkezi hata yönetimi + dil

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();   // /openapi/v1.json
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Airport Management API v1");
        options.DocumentTitle = "Airport Management API";
    });
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors("web");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

// Entegrasyon testlerinde WebApplicationFactory<Program> kullanabilmek için
public partial class Program;
