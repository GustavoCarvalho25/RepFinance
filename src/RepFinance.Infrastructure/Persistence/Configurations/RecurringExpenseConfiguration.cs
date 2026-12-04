using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RepFinance.Domain.Entities;
using RepFinance.Infrastructure.Persistence.Converters;

namespace RepFinance.Infrastructure.Persistence.Configurations;

internal sealed class RecurringExpenseConfiguration : IEntityTypeConfiguration<RecurringExpense>
{
    public void Configure(EntityTypeBuilder<RecurringExpense> builder)
    {
        builder.ToTable("RecurringExpenses");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Description).HasMaxLength(200).IsRequired();
        builder.Property(r => r.Category).HasConversion<string>().HasMaxLength(30).IsRequired();
        // Nullable: bills like electricity have no default (they become pending when the month is opened).
        // A converter written for Money also works for Money?: EF never passes null to it.
        builder.Property(r => r.DefaultAmount).HasConversion<MoneyConverter>().HasPrecision(12, 2);
        builder.Property(r => r.IsActive).IsRequired();
    }
}
