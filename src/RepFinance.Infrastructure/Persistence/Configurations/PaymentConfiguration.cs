using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RepFinance.Domain.Entities;

namespace RepFinance.Infrastructure.Persistence.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.ResidentId).IsRequired();
        builder.Property(p => p.Amount).IsRequired(); // signed: negative = refund from the house
        builder.Property(p => p.PaidOn).IsRequired();  // DateOnly → Postgres "date"
        builder.Property(p => p.ExternalReference).HasMaxLength(64);
        builder.Property(p => p.Note).HasMaxLength(200);

        builder.HasIndex(p => p.ExternalReference);
    }
}
