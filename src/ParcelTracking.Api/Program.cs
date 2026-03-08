using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Asp.Versioning;
using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using ParcelTracking.Api.Authentication;
using ParcelTracking.Api.Middleware;
using ParcelTracking.Application.Common;
using ParcelTracking.Application.Services;
using ParcelTracking.Application.Validators;
using ParcelTracking.Infrastructure.Data;
using ParcelTracking.Infrastructure.Health;
using ParcelTracking.Infrastructure.TimeZones;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// CORS
if (builder.Environment.IsDevelopment())
{
    _ = builder.Services.AddCors(options =>
    {
        options.AddPolicy("Frontend", policy =>
            policy.AllowAnyOrigin()
                  .AllowAnyMethod()
                  .AllowAnyHeader());
    });
}
else
{
    _ = builder.Services.AddCors(options =>
    {
        options.AddPolicy("Frontend", policy =>
            policy.WithOrigins("https://tracking.example.com")
                  .WithMethods("GET", "POST", "PUT", "DELETE")
                  .WithHeaders("Content-Type", "Authorization"));
    });
}

// Rate limit
builder.Services.AddRateLimiter(options =>
{
    _ = options.AddPolicy("PerClient", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 100,
                Window = TimeSpan.FromMinutes(1)
            }));

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.OnRejected = async (context, ct) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            title = "Too Many Requests",
            status = 429,
            detail = "Rate limit exceeded. Try again later."
        }, ct);
    };
});

builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

builder.Services.AddResponseCaching();
builder.Services.AddValidatorsFromAssemblyContaining<CreateDeliveryConfirmationRequestValidator>();
builder.Services.AddFluentValidationAutoValidation();

// EF Core
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Instance =
            $"{context.HttpContext.Request.Method} " +
            $"{context.HttpContext.Request.Path}";
    };
});

builder.Services.AddDbContext<ParcelTrackingDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IParcelTrackingDbContext, ParcelTrackingDbContext>();
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddScoped<IParcelService, ParcelService>();
builder.Services.AddScoped<ITrackingEventService, TrackingEventService>();
builder.Services.AddScoped<IDeliveryConfirmationService, DeliveryConfirmationService>();
builder.Services.AddScoped<IDeliveryEstimationService, DeliveryEstimationService>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<ITimeZoneResolver, SimpleTimeZoneResolver>();


// Authentication
builder.Services.AddAuthentication("ApiKey")
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
        "ApiKey", options => { });

builder.Services.AddAuthorization();

// Api versioning
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
    options.ApiVersionReader = new UrlSegmentApiVersionReader();
})
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
});

// OpenAPI
builder.Services.AddOpenApi(options =>
{
    _ = options.AddDocumentTransformer((document, context, ct) =>
    {
        document.Info.Title = "Parcel Tracking API";
        document.Info.Version = "v1";
        document.Info.Description = "A carrier-style parcel tracking REST API";
        return Task.CompletedTask;
    });

    _ = options.AddDocumentTransformer((document, context, ct) =>
         {
             var securitySchemes = new Dictionary<string, IOpenApiSecurityScheme>
             {
                 ["ApiKey"] = new OpenApiSecurityScheme
                 {
                     Type = SecuritySchemeType.ApiKey,
                     Name = "X-Api-Key",
                     In = ParameterLocation.Header,
                     Description = "API key passed in the X-Api-Key header"
                 }
             };

             document.Components ??= new OpenApiComponents();
             document.Components.SecuritySchemes = securitySchemes;

             var apiKeyReference = new OpenApiSecuritySchemeReference("ApiKey", document);

             var securityRequirement = new OpenApiSecurityRequirement
             {
            { apiKeyReference, new List<string>() }
             };

             document.Security?.Add(securityRequirement);

             return Task.CompletedTask;
         });

    _ = options.AddSchemaTransformer((schema, context, cancellationToken) =>
    {
        if (context.JsonTypeInfo.Type.IsEnum)
        {
            schema.Type = JsonSchemaType.String;
            schema.Format = null;
            schema.Enum = [.. Enum.GetNames(context.JsonTypeInfo.Type)];
        }
        return Task.CompletedTask;
    });
});

// Controllers
builder.Services.AddControllers()
   .AddNewtonsoftJson(options =>        // <-- add this
    {
        options.SerializerSettings.Converters.Add(
            new Newtonsoft.Json.Converters.StringEnumConverter());
    });
// .AddJsonOptions(options =>
// {
//     options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
// });

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    _ = app.MapOpenApi();
    _ = app.MapScalarApiReference();
}

if (args.Contains("--seed"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider
        .GetRequiredService<ParcelTrackingDbContext>();
    _ = await db.Database.EnsureCreatedAsync();
    await DataSeeder.SeedAsync(db);
    Console.WriteLine("Database seeded successfully.");
    return;
}

app.UseMiddleware<RequestLoggingMiddleware>();
app.UseCors("Frontend");
app.UseRateLimiter();
app.UseResponseCaching();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false // No checks, just confirms the process is running
}).DisableRateLimiting();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
}).DisableRateLimiting();
if (app.Environment.IsEnvironment("Testing"))
{
    _ = app.MapControllers();
}
else
{
    _ = app.MapControllers().RequireRateLimiting("PerClient");
}
app.UseStatusCodePages();

app.Run();
public partial class Program { }
