using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.Entities;

/// <summary>Published → residents pay and bills are paid → Closed.</summary>
public class SettlementTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 10);

    private readonly Resident _oscar = new("Oscar");
    private readonly Resident _tonny = new("Tonny");

    [Fact]
    public void PayingEverythingAndEveryBill_ShouldAllowClosing()
    {
        // Arrange
        var (period, rent) = PublishedPeriod();

        // Act
        period.RecordPayment(_oscar.Id, period.BalanceOf(_oscar.Id), Today, "pdf:oscar");
        period.RecordPayment(_tonny.Id, period.BalanceOf(_tonny.Id), Today, "pdf:tonny");
        period.MarkExpenseAsPaid(rent.Id, Today, paidFromPersonalAccount: true);
        period.Close();

        // Assert
        period.Status.Should().Be(BillingPeriodStatus.Closed);
        period.IsSettled.Should().BeTrue();
    }

    [Fact]
    public void PurchasesPaidByResidents_AreNotBillsToPay()
    {
        // Arrange: Tonny bought groceries himself (discounted from his rent)
        var period = new BillingPeriod(new ReferenceMonth(2026, 11), BillingSettings.Default);
        AssignBoth(period);
        var rent = period.AddExpense(ExpenseCategory.Rent, "Aluguel", new Money(1000m));
        period.AddExpense(ExpenseCategory.Groceries, "Mercado", new Money(50m), paidByResidentId: _tonny.Id);
        period.Publish(Now);

        // Act
        period.RecordPayment(_oscar.Id, period.BalanceOf(_oscar.Id), Today);
        period.RecordPayment(_tonny.Id, period.BalanceOf(_tonny.Id), Today);
        period.MarkExpenseAsPaid(rent.Id, Today);
        period.Close();

        // Assert
        period.Status.Should().Be(BillingPeriodStatus.Closed);
    }

    [Fact]
    public void Close_WhenSomeoneHasNotPaid_ShouldSayWho()
    {
        var (period, rent) = PublishedPeriod();
        period.RecordPayment(_oscar.Id, period.BalanceOf(_oscar.Id), Today);

        var act = () => period.Close();

        act.Should().Throw<DomainException>().WithMessage("*Tonny*Aluguel*");
    }

    [Fact]
    public void PartialPayment_ShouldLeaveTheRestAsBalance()
    {
        var (period, _) = PublishedPeriod();
        var due = period.BalanceOf(_oscar.Id);

        period.RecordPayment(_oscar.Id, new Money(100m), Today);

        period.BalanceOf(_oscar.Id).Should().Be(due - new Money(100m));
    }

    [Fact]
    public void NegativeAmountDue_IsSettledByARefundFromTheHouse()
    {
        // Arrange: Tonny bought R$ 1.000 of groceries, much more than his own rent
        var period = new BillingPeriod(new ReferenceMonth(2026, 11), BillingSettings.Default);
        AssignBoth(period);
        period.AddExpense(ExpenseCategory.Rent, "Aluguel", new Money(200m));
        period.AddExpense(ExpenseCategory.Groceries, "Mercado", new Money(1000m), paidByResidentId: _tonny.Id);
        period.Publish(Now);
        var balance = period.BalanceOf(_tonny.Id);

        // Act: the house sends him the difference (a negative payment)
        period.RecordPayment(_tonny.Id, balance, Today, "pdf:refund");

        // Assert
        balance.IsNegative.Should().BeTrue();
        period.BalanceOf(_tonny.Id).Should().Be(Money.Zero);
    }

    [Fact]
    public void SameStatementLine_CannotBeUsedTwice()
    {
        var (period, rent) = PublishedPeriod();
        period.RecordPayment(_oscar.Id, new Money(10m), Today, "pdf:same");

        var act = () => period.MarkExpenseAsPaid(rent.Id, Today, "pdf:same");

        act.Should().Throw<DomainException>().WithMessage("*already used*");
    }

    [Fact]
    public void RecordPayment_BeforePublishing_ShouldThrow()
    {
        var period = new BillingPeriod(new ReferenceMonth(2026, 11), BillingSettings.Default);
        AssignBoth(period);

        var act = () => period.RecordPayment(_oscar.Id, new Money(10m), Today);

        act.Should().Throw<DomainException>().WithMessage("*published*");
    }

    [Fact]
    public void Reopen_WithPayments_ShouldThrow()
    {
        var (period, _) = PublishedPeriod();
        period.RecordPayment(_oscar.Id, new Money(10m), Today);

        var act = () => period.Reopen();

        act.Should().Throw<DomainException>().WithMessage("*Remove the payments*");
    }

    [Fact]
    public void Reopen_AClosedPeriod_ShouldGoBackToPublishedKeepingPayments()
    {
        // Arrange
        var (period, rent) = PublishedPeriod();
        period.RecordPayment(_oscar.Id, period.BalanceOf(_oscar.Id), Today);
        period.RecordPayment(_tonny.Id, period.BalanceOf(_tonny.Id), Today);
        period.MarkExpenseAsPaid(rent.Id, Today);
        period.Close();

        // Act
        period.Reopen();

        // Assert
        period.Status.Should().Be(BillingPeriodStatus.Published);
        period.Payments.Should().HaveCount(2);
    }

    private (BillingPeriod Period, Expense Rent) PublishedPeriod()
    {
        var period = new BillingPeriod(new ReferenceMonth(2026, 11), BillingSettings.Default);
        AssignBoth(period);
        var rent = period.AddExpense(ExpenseCategory.Rent, "Aluguel", new Money(1000m));
        period.Publish(Now);
        return (period, rent);
    }

    private void AssignBoth(BillingPeriod period)
    {
        period.AssignResident(_oscar, new Room("Suíte", new RoomScore(9m), 1));
        period.AssignResident(_tonny, new Room("Quarto", new RoomScore(7m), 1));
    }
}
