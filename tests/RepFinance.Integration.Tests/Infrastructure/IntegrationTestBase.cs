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
    protected RepFinanceDbContext CreateContext() => fixture.CreateContext();

    public async Task InitializeAsync()
    {
        await using var context = CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            """TRUNCATE TABLE "BillingPeriods", "Residents", "Rooms", "RecurringExpenses", "ImportRules" CASCADE;""");
    }

    public Task DisposeAsync() => Task.CompletedTask;
}
