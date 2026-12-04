using Microsoft.EntityFrameworkCore;
using RepFinance.Infrastructure.Persistence;

namespace RepFinance.Integration.Tests.Infrastructure;

/// <summary>
/// Every test starts with empty tables. Tests in the same collection run one at a time,
/// so they never see each other's data.
/// </summary>
[Collection(PostgresCollection.Name)]
public abstract class IntegrationTestBase(PostgresFixture fixture) : IAsyncLifetime
{
    protected RepFinanceDbContext CreateContext(Guid? houseId = null) => fixture.CreateContext(houseId);

    public async Task InitializeAsync()
    {
        await using var context = CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            """TRUNCATE TABLE "BillingPeriods", "Residents", "Rooms", "RecurringExpenses", "ImportRules", "Houses", "AspNetUsers" CASCADE;""");

        // Every house-owned row needs its house
        await context.Database.ExecuteSqlRawAsync(
            """INSERT INTO "Houses" ("Id", "Name", "Slug", "CreatedAt") VALUES ({0}, 'Casa de teste', 'casa-de-teste', now())""",
            PostgresFixture.TestHouseId);
    }

    public Task DisposeAsync() => Task.CompletedTask;
}
