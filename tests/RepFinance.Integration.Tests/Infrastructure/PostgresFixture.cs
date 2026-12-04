using Microsoft.EntityFrameworkCore;
using RepFinance.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace RepFinance.Integration.Tests.Infrastructure;

/// <summary>
/// Starts ONE real Postgres container for all tests in the collection (in RefactorScore each test
/// class started its own Mongo container, which is much slower).
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:17")
        .Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        // TODO (after the first migration is committed): replace with context.Database.MigrateAsync()
        // so the tests also validate the migrations themselves.
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public RepFinanceDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<RepFinanceDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options);
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}
