using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RepFinance.Application.Common;
using RepFinance.Domain.Entities;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;
using RepFinance.Infrastructure.Identity;
using RepFinance.Infrastructure.Persistence.Converters;

namespace RepFinance.Infrastructure.Persistence;

/// <summary>
/// One database for every house. The house data (residents, rooms, months, recurring bills, rules) carries a
/// "HouseId" column that the domain never sees (a shadow property):
/// <list type="bullet">
/// <item>reading: a global filter only returns rows of the current house (<see cref="ICurrentHouse"/>);</item>
/// <item>saving: new rows get the current house; saving house data without a house is refused.</item>
/// </list>
/// Identity's tables (accounts) live here too, but are not per house: a person can be in many houses.
/// So do the keys that sign the sign-in cookie (<see cref="DataProtectionKeys"/>): kept in the database, a deploy
/// or a restart does not sign everyone out (the free host has no disk that survives).
/// </summary>
public sealed class RepFinanceDbContext(DbContextOptions<RepFinanceDbContext> options, ICurrentHouse? currentHouse = null)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options), IUnitOfWork, IDataProtectionKeyContext
{
    public const string HouseIdColumn = "HouseId";

    /// <summary>The aggregates that belong to a house (their child tables follow them).</summary>
    internal static readonly Type[] HouseOwnedTypes =
        [typeof(Resident), typeof(Room), typeof(BillingPeriod), typeof(RecurringExpense), typeof(ImportRule), typeof(ResidentPurchase)];

    public DbSet<House> Houses => Set<House>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<Resident> Residents => Set<Resident>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<BillingPeriod> BillingPeriods => Set<BillingPeriod>();
    public DbSet<RecurringExpense> RecurringExpenses => Set<RecurringExpense>();
    public DbSet<ImportRule> ImportRules => Set<ImportRule>();
    public DbSet<ResidentPurchase> ResidentPurchases => Set<ResidentPurchase>();

    /// <summary>Not filtered by house: an invite is opened by someone who is not in the house yet.</summary>
    public DbSet<HouseInvite> HouseInvites => Set<HouseInvite>();

    /// <summary>Read by the query filters every time a query runs (EF turns it into a SQL parameter).</summary>
    private Guid CurrentHouseId => currentHouse?.HouseId ?? Guid.Empty;

    private bool IncludeDeletedMonths => currentHouse?.IncludeDeletedMonths ?? false;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder); // Identity tables

        modelBuilder.Entity<AppUser>(user =>
        {
            user.Property(u => u.DisplayName).HasMaxLength(100).IsRequired();
            user.Property(u => u.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        });

        // The house column first: the configurations below use it in their unique indexes
        foreach (var type in HouseOwnedTypes)
        {
            var entity = modelBuilder.Entity(type);
            entity.Property<Guid>(HouseIdColumn).IsRequired();
            entity.HasIndex(HouseIdColumn);
            entity.HasOne(typeof(House)).WithMany().HasForeignKey(HouseIdColumn).OnDelete(DeleteBehavior.Restrict);
        }

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RepFinanceDbContext).Assembly);

        modelBuilder.Entity<Resident>().HasQueryFilter(e => EF.Property<Guid>(e, HouseIdColumn) == CurrentHouseId);
        modelBuilder.Entity<Room>().HasQueryFilter(e => EF.Property<Guid>(e, HouseIdColumn) == CurrentHouseId);
        // Months deleted by a treasurer (soft delete) are hidden too, except on the platform admin's screen
        modelBuilder.Entity<BillingPeriod>().HasQueryFilter(e =>
            EF.Property<Guid>(e, HouseIdColumn) == CurrentHouseId && (e.DeletedAt == null || IncludeDeletedMonths));
        modelBuilder.Entity<RecurringExpense>().HasQueryFilter(e => EF.Property<Guid>(e, HouseIdColumn) == CurrentHouseId);
        modelBuilder.Entity<ImportRule>().HasQueryFilter(e => EF.Property<Guid>(e, HouseIdColumn) == CurrentHouseId);
        modelBuilder.Entity<ResidentPurchase>().HasQueryFilter(e => EF.Property<Guid>(e, HouseIdColumn) == CurrentHouseId);

    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        StampHouse();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        StampHouse();
        return base.SaveChanges();
    }

    private void StampHouse()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State != EntityState.Added || !HouseOwnedTypes.Contains(entry.Metadata.ClrType)) continue;

            var houseId = entry.Property(HouseIdColumn);
            if ((Guid)houseId.CurrentValue! != Guid.Empty) continue;

            if (CurrentHouseId == Guid.Empty)
                throw new InvalidOperationException($"{entry.Metadata.ClrType.Name} belongs to a house, but this request has no house.");

            houseId.CurrentValue = CurrentHouseId;
        }
    }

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
