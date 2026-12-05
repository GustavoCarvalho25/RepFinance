using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RepFinance.Domain.Entities;

namespace RepFinance.Infrastructure.Persistence.Configurations;

internal sealed class BillingPeriodConfiguration : IEntityTypeConfiguration<BillingPeriod>
{
    private const string ForeignKey = "BillingPeriodId";

    public void Configure(EntityTypeBuilder<BillingPeriod> builder)
    {
        builder.ToTable("BillingPeriods");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();

        builder.Property(b => b.ReferenceMonth).IsRequired();
        // One billing period per month, per house; a deleted month does not block opening it again
        builder.HasIndex(RepFinanceDbContext.HouseIdColumn, nameof(BillingPeriod.ReferenceMonth)).IsUnique().HasFilter("\"DeletedAt\" IS NULL");

        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(b => b.PublishedAt);
        builder.Property(b => b.IsImported).IsRequired().HasDefaultValue(false);

        // A complex type has no identity and no table: its properties become columns of BillingPeriods
        // (Settings_SharedAreaShare, Settings_KittyPerResident).
        // Its properties are get-only (set through the constructor), so they are listed explicitly.
        builder.ComplexProperty(b => b.Settings, settings =>
        {
            settings.Property(s => s.SharedAreaShare).IsRequired();
            settings.Property(s => s.KittyPerResident).IsRequired();
            settings.Property(s => s.RentRule).HasConversion<string>().HasMaxLength(20).IsRequired();
            settings.Property(s => s.BillsRule).HasConversion<string>().HasMaxLength(20).IsRequired();
        });

        // Children with identity (they can be removed by Id) → their own tables.
        // IsRequired(): a shadow FK is nullable by default, which makes the relationship optional.
        // Then RemoveExpense would only set BillingPeriodId = NULL, leaving orphan rows behind.
        builder.HasMany(b => b.Expenses)
            .WithOne()
            .HasForeignKey(ForeignKey)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(b => b.Adjustments)
            .WithOne()
            .HasForeignKey(ForeignKey)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(b => b.Payments)
            .WithOne()
            .HasForeignKey(ForeignKey)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        // Snapshots without identity → owned collections. They only exist inside a BillingPeriod
        // and are always loaded with it.
        builder.OwnsMany(b => b.Occupancies, occupancy =>
        {
            occupancy.ToTable("Occupancies");
            occupancy.WithOwner().HasForeignKey(ForeignKey);
            occupancy.Property<int>("Id");
            occupancy.HasKey("Id");

            occupancy.Property(o => o.ResidentName).HasMaxLength(100).IsRequired();
            occupancy.Property(o => o.RoomName).HasMaxLength(100).IsRequired();
            occupancy.Property(o => o.RoomScore).IsRequired();
            occupancy.Property(o => o.Weight).HasPrecision(9, 4);
        });

        builder.OwnsMany(b => b.Statements, statement =>
        {
            statement.ToTable("ResidentStatements");
            statement.WithOwner().HasForeignKey(ForeignKey);
            statement.Property<int>("Id");
            statement.HasKey("Id");

            statement.Property(s => s.ResidentName).HasMaxLength(100).IsRequired();
            statement.Property(s => s.RoomName).HasMaxLength(100).IsRequired();
        });

        builder.OwnsMany(b => b.ExpectedExpenses, expected =>
        {
            expected.ToTable("ExpectedExpenses");
            expected.WithOwner().HasForeignKey(ForeignKey);
            expected.Property<int>("Id");
            expected.HasKey("Id");

            expected.Property(x => x.Description).HasMaxLength(200).IsRequired();
            expected.Property(x => x.Category).HasConversion<string>().HasMaxLength(30).IsRequired();
        });

        // Calculated from ExpectedExpenses and Expenses: nothing to store.
        builder.Ignore(b => b.PendingExpenses);
        builder.Ignore(b => b.HouseBills);

        // The collections are read-only properties; EF writes through the private backing fields.
        builder.Navigation(b => b.Expenses).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(b => b.Adjustments).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(b => b.Payments).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(b => b.Occupancies).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(b => b.Statements).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(b => b.ExpectedExpenses).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
