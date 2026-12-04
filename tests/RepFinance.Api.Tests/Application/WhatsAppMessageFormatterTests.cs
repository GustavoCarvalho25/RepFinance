using RepFinance.Application.BillingPeriods;
using RepFinance.Domain.Entities;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Api.Tests.Application;

/// <summary>Pure unit tests (no HTTP, no database) for the message posted in the WhatsApp group.</summary>
public class WhatsAppMessageFormatterTests
{
    [Fact]
    public void Format_ShouldListEveryoneAlphabeticallyWithDetails()
    {
        // Arrange
        ResidentStatement[] statements =
        [
            Statement("Tonny", subtotal: 497.06m, reimbursements: 235.10m),
            Statement("Chedder", subtotal: 461.56m, fines: 10m, reimbursements: 7.44m),
            Statement("Oscar", subtotal: 535.09m),
        ];

        // Act
        var message = WhatsAppMessageFormatter.Format(new ReferenceMonth(2026, 9), new Money(6475.16m), statements);

        // Assert
        message.Should().Be(
            """
            *Aluguel 09/2026* 🏠

            Total das contas: R$ 6.475,16

            • Chedder: R$ 474,12 (multa de R$ 10,00; reembolso de R$ 7,44)
            • Oscar: R$ 545,09
            • Tonny: R$ 271,96 (reembolso de R$ 235,10)
            """.ReplaceLineEndings(Environment.NewLine));
    }

    [Fact]
    public void Format_WithNegativeAmount_ShouldSayTheResidentReceives()
    {
        // Arrange: bought more for the house than their own rent
        ResidentStatement[] statements = [Statement("Tonny", subtotal: 400m, reimbursements: 460m)];

        // Act
        var message = WhatsAppMessageFormatter.Format(new ReferenceMonth(2026, 11), new Money(5000m), statements);

        // Assert: 400 + 10 (kitty) − 460 = −50
        message.Should().Contain("• Tonny: recebe R$ 50,00 (reembolso de R$ 460,00)");
    }

    private static ResidentStatement Statement(string name, decimal subtotal, decimal fines = 0m, decimal reimbursements = 0m) =>
        new(
            ResidentId: Guid.NewGuid(),
            ResidentName: name,
            RoomName: "Quarto",
            SharedAreaShare: Money.Zero,
            RoomShare: Money.Zero,
            ExpensesShare: Money.Zero,
            RentSubtotal: new Money(subtotal),
            Kitty: new Money(10m),
            Fines: new Money(fines),
            Reimbursements: new Money(reimbursements),
            Discounts: Money.Zero);
}
