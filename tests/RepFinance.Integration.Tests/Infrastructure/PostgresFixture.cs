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

        // Same migrations that run in production, so the tests also validate the migrations themselves
        // (EnsureCreated would build the schema straight from the model and hide a broken migration).
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>The house every repository test works in (created by <see cref="IntegrationTestBase"/>).</summary>
    public static readonly Guid TestHouseId = Guid.Parse("0190a000-0000-7000-8000-000000000001");

    public RepFinanceDbContext CreateContext(Guid? houseId = null) =>
        new(new DbContextOptionsBuilder<RepFinanceDbContext>()
                .UseNpgsql(_container.GetConnectionString())
                .Options,
            new FixedHouse(houseId ?? TestHouseId));

    private sealed record FixedHouse(Guid? HouseId) : RepFinance.Application.Common.ICurrentHouse;
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}
