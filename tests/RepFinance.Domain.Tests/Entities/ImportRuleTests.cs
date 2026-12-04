using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.Entities;

public class ImportRuleTests
{
    [Theory]
    [InlineData("PAGAMENTO DE PIX QR CODE CPFL PAULISTA")]
    [InlineData("pagamento de pix qr code cpfl paulista")]
    [InlineData("PAGAMENTO   DE PIX  CPFL   PAULISTA")]
    public void Matches_ShouldIgnoreCaseAndExtraSpaces(string statementText)
    {
        new ImportRule("cpfl paulista", ExpenseCategory.Electricity).Matches(statementText).Should().BeTrue();
    }

    [Fact]
    public void Matches_ShouldIgnoreAccents()
    {
        var rule = new ImportRule("Fátima", ExpenseCategory.Housekeeping, "Faxina");

        rule.Pattern.Should().Be("FATIMA");
        rule.Matches("PIX ENVIADO MARIA DE FATIMA").Should().BeTrue();
    }

    [Fact]
    public void Constructor_WithTooShortPattern_ShouldThrow()
    {
        var act = () => new ImportRule("ab", ExpenseCategory.Other);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void RecurringExpense_ShouldStartActiveAndValidateAmount()
    {
        var housekeeper = new RecurringExpense("Fátima", ExpenseCategory.Housekeeping, new Money(600m));
        housekeeper.IsActive.Should().BeTrue();

        var act = () => housekeeper.Update("Fátima", ExpenseCategory.Housekeeping, new Money(-1m));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void RecurringExpense_WithZeroAmount_ShouldHaveNoDefault()
    {
        var electricity = new RecurringExpense("Luz", ExpenseCategory.Electricity, Money.Zero);

        electricity.DefaultAmount.Should().BeNull();
    }
}
