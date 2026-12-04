using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;

namespace RepFinance.Infrastructure.Persistence.Configurations;

internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.ToTable("Expenses");
        builder.HasKey(e => e.Id);

        // Important: without this, EF assumes a child that already has an Id is an existing row and
        // issues an UPDATE instead of an INSERT (DbUpdateConcurrencyException: 0 rows affected).
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Category).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(200).IsRequired();
        builder.Property(e => e.Amount).IsRequired();
        builder.Property(e => e.PaidByResidentId);
        // Default for rows created before this column existed: they were all typed by hand.
        builder.Property(e => e.Source).HasConversion<string>().HasMaxLength(20).IsRequired()
            .HasDefaultValue(ExpenseSource.Manual)
            .HasSentinel(ExpenseSource.Manual); // "Manual" is both the default and what EF may omit on insert
        builder.Property(e => e.ExternalReference).HasMaxLength(64);

        builder.Property(e => e.RecurringExpenseId);

        builder.Property(e => e.PaidOn);
        builder.Property(e => e.PaymentReference).HasMaxLength(64);
        builder.Property(e => e.PaidFromPersonalAccount).IsRequired().HasDefaultValue(false);

        // Fast "was this statement line already imported?" lookups
        builder.HasIndex(e => e.ExternalReference);
        builder.HasIndex(e => e.PaymentReference);
    }
}
