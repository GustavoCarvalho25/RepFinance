using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RepFinance.Domain.Entities;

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
        builder.Property(r => r.DefaultAmount).IsRequired();
        builder.Property(r => r.IsActive).IsRequired();
    }
}
