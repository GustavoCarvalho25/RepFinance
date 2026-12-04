using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RepFinance.Domain.Entities;

namespace RepFinance.Infrastructure.Persistence.Configurations;

internal sealed class ImportRuleConfiguration : IEntityTypeConfiguration<ImportRule>
{
    public void Configure(EntityTypeBuilder<ImportRule> builder)
    {
        builder.ToTable("ImportRules");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Pattern).HasMaxLength(100).IsRequired();
        builder.HasIndex(RepFinanceDbContext.HouseIdColumn, nameof(ImportRule.Pattern)).IsUnique();
        builder.Property(r => r.Category).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(r => r.Description).HasMaxLength(200);
        builder.Property(r => r.Ignore).IsRequired().HasDefaultValue(false);
    }
}
