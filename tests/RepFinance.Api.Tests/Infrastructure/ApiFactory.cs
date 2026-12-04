using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RepFinance.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace RepFinance.Api.Tests.Infrastructure;

/// <summary>
/// Runs the REAL API in memory (no network port) against a REAL Postgres in Docker.
/// Requests go through routing, JSON, validation, the exception handler and EF Core: the whole stack.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder()
        .WithImage("postgres:17")
        .Build();

    public async Task InitializeAsync()
    {
        await _database.StartAsync();

        // Program reads the connection string while starting; environment variables override
        // appsettings.Development.json, so the API talks to the test container instead of docker-compose.
        Environment.SetEnvironmentVariable("ConnectionStrings__RepFinance", _database.GetConnectionString());

        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<RepFinanceDbContext>().Database.MigrateAsync();
    }

    public async Task ResetDatabaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<RepFinanceDbContext>();
        await context.Database.ExecuteSqlRawAsync(
            """TRUNCATE TABLE "BillingPeriods", "Residents", "Rooms", "RecurringExpenses", "ImportRules", "Houses", "AspNetUsers" CASCADE;""");
    }

    /// <summary>Approves an account (what the platform admin screen will do).</summary>
    public async Task ActivateAsync(string email)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<RepFinanceDbContext>();
        await context.Database.ExecuteSqlRawAsync(
            """UPDATE "AspNetUsers" SET "Status" = 'Active' WHERE "NormalizedEmail" = {0}""", email.ToUpperInvariant());
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
