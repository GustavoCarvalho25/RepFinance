using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RepFinance.Domain.Entities;
using RepFinance.Infrastructure.Identity;

namespace RepFinance.Infrastructure.Persistence.Configurations;

internal sealed class HouseConfiguration : IEntityTypeConfiguration<House>
{
    public void Configure(EntityTypeBuilder<House> builder)
    {
        builder.ToTable("Houses");
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedNever();

        builder.Property(h => h.Name).HasMaxLength(100).IsRequired();
        builder.Property(h => h.Slug).HasMaxLength(64).IsRequired();
        builder.HasIndex(h => h.Slug).IsUnique();
        builder.Property(h => h.PrimaryColor).HasMaxLength(7);
        builder.Property(h => h.SidebarColor).HasMaxLength(7);
        builder.Property(h => h.PixKey).HasMaxLength(77);
        builder.Property(h => h.LegacySpreadsheetImport).HasDefaultValue(false);
        builder.Property(h => h.PixReceiverName).HasMaxLength(100);
        builder.Property(h => h.PixCity).HasMaxLength(60);

        builder.OwnsMany(h => h.Members, member =>
        {
            member.ToTable("HouseMembers");
            member.WithOwner().HasForeignKey("HouseId");
            member.HasKey("HouseId", nameof(HouseMember.UserId));
            member.Property(m => m.Role).HasConversion<string>().HasMaxLength(20);
            member.HasIndex(m => m.UserId);
            member.HasOne<AppUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Navigation(h => h.Members).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
