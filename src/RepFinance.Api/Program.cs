using RepFinance.Infrastructure;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Local: appsettings.Development.json (docker-compose Postgres).
// Production: environment variable ConnectionStrings__RepFinance (Neon), set on Render.
var connectionString = builder.Configuration.GetConnectionString("RepFinance")
    ?? throw new InvalidOperationException("Connection string 'RepFinance' was not found.");

builder.Services.AddInfrastructure(connectionString);

// Generates the OpenAPI document (the JSON that describes every endpoint) from the code itself.
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                    // GET /openapi/v1.json
    app.MapScalarApiReference(options => // GET /scalar  (interactive UI, the modern replacement for Swagger UI)
        options.WithTitle("RepFinance API"));

    app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();
}

// Used by Render's health check and by the frontend to "wake up" the API after a cold start.
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTimeOffset.UtcNow }))
    .WithName("HealthCheck")
    .WithSummary("Checks whether the API is running")
    .WithTags("System");

app.Run();
