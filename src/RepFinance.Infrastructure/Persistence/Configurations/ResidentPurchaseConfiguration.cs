using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RepFinance.Domain.Entities;

namespace RepFinance.Infrastructure.Persistence.Configurations;

internal sealed class ResidentPurchaseConfiguration : IEntityTypeConfiguration<ResidentPurchase>
{
    public void Configure(EntityTypeBuilder<ResidentPurchase> builder)
    {
        builder.ToTable("ResidentPurchases");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.ResidentName).HasMaxLength(100).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Category).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(p => p.Amount).IsRequired();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.RemovalReason).HasMaxLength(300);

        builder.HasIndex(p => p.ResidentId);
        builder.HasIndex(p => p.ExpenseId);
    }
}

internal sealed class HouseInviteConfiguration : IEntityTypeConfiguration<HouseInvite>
{
    public void Configure(EntityTypeBuilder<HouseInvite> builder)
    {
        builder.ToTable("HouseInvites");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.TokenHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(i => i.TokenHash).IsUnique();
        builder.HasOne<House>().WithMany().HasForeignKey(i => i.HouseId).OnDelete(DeleteBehavior.Cascade);
    }
}
