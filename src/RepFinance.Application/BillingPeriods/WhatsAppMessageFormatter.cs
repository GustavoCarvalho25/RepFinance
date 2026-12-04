using System.Globalization;
using System.Text;
using RepFinance.Domain.Entities;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.BillingPeriods;

/// <summary>
/// Builds the text posted in the house's WhatsApp group ("Lançar no grupo o que precisam pagar").
/// *text* is bold in WhatsApp.
/// </summary>
public static class WhatsAppMessageFormatter
{
    private static readonly CultureInfo Brazil = CultureInfo.GetCultureInfo("pt-BR");

    public static string Format(ReferenceMonth month, Money totalExpenses, IEnumerable<ResidentStatement> statements)
    {
        var builder = new StringBuilder()
            .AppendLine($"*Aluguel {month.Month:D2}/{month.Year}* 🏠")
            .AppendLine()
            .AppendLine($"Total das contas: {Currency(totalExpenses)}")
            .AppendLine();

        foreach (var statement in statements.OrderBy(s => s.ResidentName, StringComparer.Create(Brazil, ignoreCase: true)))
            builder.AppendLine($"• {statement.ResidentName}: {Currency(statement.AmountDue)}{Details(statement)}");

        return builder.ToString().TrimEnd();
    }

    private static string Details(ResidentStatement statement)
    {
        var details = new List<string>();

        if (statement.Fines.IsPositive)
            details.Add($"multa de {Currency(statement.Fines)}");

        if (statement.Reimbursements.IsPositive)
            details.Add($"reembolso de {Currency(statement.Reimbursements)}");

        if (statement.Discounts.IsPositive)
            details.Add($"desconto de {Currency(statement.Discounts)}");

        return details.Count == 0 ? string.Empty : $" ({string.Join("; ", details)})";
    }

    // "N2" instead of "C": "C" uses a non-breaking space after "R$", which looks odd when copied.
    private static string Currency(Money money) => $"R$ {money.Amount.ToString("N2", Brazil)}";
}
