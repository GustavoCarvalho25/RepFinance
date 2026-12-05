using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using RepFinance.Api.Admin;
using RepFinance.Api.Auth;
using RepFinance.Api.Endpoints;
using RepFinance.Application.Common;
using RepFinance.Application.Houses;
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

builder.Services.AddInfrastructure(connectionString, builder.Configuration.GetSection("Email").Get<RepFinance.Infrastructure.Email.EmailOptions>());

// Who is calling and which house: one object per request, filled by RequestContextMiddleware
builder.Services.AddScoped<RequestContext>();
builder.Services.AddScoped<ICurrentHouse>(provider => provider.GetRequiredService<RequestContext>());
builder.Services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<RequestContext>());

// Sign-in with an HttpOnly cookie (Identity). An API answers 401/403 instead of redirecting to a login page.
// Production with the frontend on another domain needs Auth:CrossSiteCookie=true (SameSite=None; Secure).
var crossSiteCookie = builder.Configuration.GetValue<bool>("Auth:CrossSiteCookie");
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "repfin.auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = crossSiteCookie ? SameSiteMode.None : SameSiteMode.Lax;
    options.Cookie.SecurePolicy = crossSiteCookie ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromDays(30);
    options.SlidingExpiration = true;
    options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
});
builder.Services.AddAuthorization();

// Use cases (one instance per request, like the DbContext they depend on)
builder.Services.AddScoped<HouseService>();
builder.Services.AddScoped<RepFinance.Application.Purchases.ResidentPurchaseService>();
builder.Services.AddScoped<RepFinance.Application.Portal.PortalService>();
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
builder.Services.AddScoped<TemplateImportService>();
builder.Services.AddSingleton(TimeProvider.System); // injectable clock: tests can replace it

// CORS: in production the frontend (Render static site) lives on another domain than the API.
// Locally the Vite proxy makes them the same origin, so this list can stay empty.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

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

// In production the API also serves the built frontend (wwwroot): one address, so the sign-in cookie is first-party
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors();
app.UseMiddleware<CsrfHeaderMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<RequestContextMiddleware>();

// Locally the database always follows the code: pulling a branch with new migrations is enough.
// In production only when Database:MigrateOnStartup=true (the free host has no deploy step to run them).
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var database = scope.ServiceProvider.GetRequiredService<RepFinance.Infrastructure.Persistence.RepFinanceDbContext>();
    await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.MigrateAsync(database.Database);
}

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

app.MapAuthEndpoints();
app.MapHouseEndpoints();
app.MapAdminEndpoints();
app.MapInviteEndpoints();

// Everything about one house lives under /api/houses/{houseId}/...: signed in, and a treasurer of that house
// (or a platform admin). RequestContextMiddleware checks the membership and sets the house for the database.
var house = app.MapGroup("/api/houses/{houseId:guid}")
    .RequireAuthorization()
    .WithMetadata(new HouseScopedMetadata());

house.MapResidentEndpoints();
house.MapRoomEndpoints();
house.MapBillingPeriodEndpoints();
house.MapSettingsEndpoints();
house.MapInsightsEndpoints();
house.MapSettlementEndpoints();
house.MapHistoryEndpoints();
house.MapPortalEndpoints();
house.MapInviteCreation();
house.MapMemberEndpoints();

// Any other path that is not the API is a page of the frontend (Vue router): send its index.html
app.MapFallbackToFile("{*path:regex(^(?!api/|health).*$)}", "index.html");

app.Run();

// Makes the auto-generated Program class visible to WebApplicationFactory<Program> in the API tests.
public partial class Program;
