using System.Text.Json.Serialization;
using RepFinance.Api.Endpoints;
using RepFinance.Api.ErrorHandling;
using RepFinance.Application.BankStatements;
using RepFinance.Application.BillingPeriods;
using RepFinance.Application.CashFlow;
using RepFinance.Application.Dashboard;
using RepFinance.Application.ImportRules;
using RepFinance.Application.Imports;
using RepFinance.Application.RecurringExpenses;
using RepFinance.Application.Residents;
using RepFinance.Application.Rooms;
using RepFinance.Application.Settlements;
using RepFinance.Infrastructure;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Local: appsettings.Development.json (docker-compose Postgres).
// Production: environment variable ConnectionStrings__RepFinance (Neon), set on Render.
var connectionString = builder.Configuration.GetConnectionString("RepFinance")
    ?? throw new InvalidOperationException("Connection string 'RepFinance' was not found.");

builder.Services.AddInfrastructure(connectionString);

// Use cases (one instance per request, like the DbContext they depend on)
builder.Services.AddScoped<ResidentService>();
builder.Services.AddScoped<RoomService>();
builder.Services.AddScoped<BillingPeriodService>();
builder.Services.AddScoped<RecurringExpenseService>();
builder.Services.AddScoped<ImportRuleService>();
builder.Services.AddScoped<BankStatementService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<RepFinance.Application.Expenses.ExpenseCatalogService>();
builder.Services.AddScoped<RepFinance.Application.Exports.SpreadsheetExportService>();
builder.Services.AddScoped<SettlementService>();
builder.Services.AddScoped<ResidentHistoryService>();
builder.Services.AddScoped<CashFlowService>();
builder.Services.AddScoped<HistoryImportService>();
builder.Services.AddSingleton(TimeProvider.System); // injectable clock: tests can replace it

// CORS: in production the frontend (Render static site) lives on another domain than the API.
// Locally the Vite proxy makes them the same origin, so this list can stay empty.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

// Errors as RFC 9457 Problem Details, all handled in one place
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

// Enums travel as text ("Groceries") instead of numbers (8)
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Generates the OpenAPI document (the JSON that describes every endpoint) from the code itself.
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();
app.UseCors();

if (app.Environment.IsDevelopment())
{
    // Locally the database always follows the code: pulling a branch with new migrations is enough.
    // In production migrations are applied on purpose, as a deploy step, never silently at startup.
    await using (var scope = app.Services.CreateAsyncScope())
    {
        var database = scope.ServiceProvider.GetRequiredService<RepFinance.Infrastructure.Persistence.RepFinanceDbContext>();
        await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.MigrateAsync(database.Database);
    }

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

app.MapResidentEndpoints();
app.MapRoomEndpoints();
app.MapBillingPeriodEndpoints();
app.MapSettingsEndpoints();
app.MapInsightsEndpoints();
app.MapSettlementEndpoints();
app.MapHistoryEndpoints();

app.Run();

// Makes the auto-generated Program class visible to WebApplicationFactory<Program> in the API tests.
public partial class Program;
