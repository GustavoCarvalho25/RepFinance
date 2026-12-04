using Microsoft.EntityFrameworkCore;
using RepFinance.Domain.Entities;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;
using RepFinance.Infrastructure.Persistence.Converters;

namespace RepFinance.Infrastructure.Persistence;

public sealed class RepFinanceDbContext(DbContextOptions<RepFinanceDbContext> options)
    : DbContext(options), IUnitOfWork
{
    public DbSet<Resident> Residents => Set<Resident>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<BillingPeriod> BillingPeriods => Set<BillingPeriod>();
    public DbSet<RecurringExpense> RecurringExpenses => Set<RecurringExpense>();
    public DbSet<ImportRule> ImportRules => Set<ImportRule>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RepFinanceDbContext).Assembly);

    /// <summary>
    /// "Pre-convention" configuration: every property of these types, in any entity, owned type or
    /// complex type, gets the same converter and column precision. No need to repeat it per property.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Money>()
            .HaveConversion<MoneyConverter>()
            .HavePrecision(12, 2);

        // Scores are averages such as 59/6 = 9.8333…; no fixed scale so nothing is truncated.
        configurationBuilder.Properties<RoomScore>()
            .HaveConversion<RoomScoreConverter>();

        configurationBuilder.Properties<Percentage>()
            .HaveConversion<PercentageConverter>()
            .HavePrecision(5, 4);

        configurationBuilder.Properties<ReferenceMonth>()
            .HaveConversion<ReferenceMonthConverter>();
    }
}
