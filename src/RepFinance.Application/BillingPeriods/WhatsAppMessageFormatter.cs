using System.Globalization;
using System.Text;
using RepFinance.Domain.Entities;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.BillingPeriods;

/// <summary>
/// Builds the text posted in the house's WhatsApp group ("Lançar no grupo o que precisam pagar").
/// *text* is bold in WhatsApp.
/// A negative amount means the resident spent more for the house than their own rent:
/// the house pays them back, so the line says "recebe" instead of showing a negative value.
/// </summary>
public static class WhatsAppMessageFormatter
{
    private static readonly CultureInfo Brazil = CultureInfo.GetCultureInfo("pt-BR");

    /// <param name="pix">The house's Pix (key, receiver, city), when the treasurer set one.</param>
    /// <param name="includePixCodes">Adds each resident's "Pix copia e cola" with their exact amount under their line.</param>
    public static string Format(
        ReferenceMonth month, Money totalExpenses, IEnumerable<ResidentStatement> statements,
        (string Key, string ReceiverName, string City)? pix = null, bool includePixCodes = false)
    {
        var builder = new StringBuilder()
            .AppendLine($"*Aluguel {month.Month:D2}/{month.Year}* 🏠")
            .AppendLine()
            .AppendLine($"Total das contas: {Currency(totalExpenses)}")
            .AppendLine();

        foreach (var statement in statements.OrderBy(s => s.ResidentName, StringComparer.Create(Brazil, ignoreCase: true)))
        {
            builder.AppendLine($"• {statement.ResidentName}: {Amount(statement.AmountDue)}{Details(statement)}");

            if (pix is { } p && includePixCodes && statement.AmountDue.IsPositive)
                builder.AppendLine(Payments.PixCode.Build(p.Key, p.ReceiverName, p.City, statement.AmountDue.Amount,
                    Payments.PixCode.TxidFor(month.ToString(), statement.ResidentName)));
        }

        if (pix is { } house)
        {
            builder.AppendLine()
                .AppendLine($"Pix: {house.Key} ({house.ReceiverName})");
            if (!includePixCodes)
                builder.AppendLine("O Pix com o valor exato de cada um está em \"Minha conta\" no RepFin.");
        }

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

    private static string Amount(Money amountDue) =>
        amountDue.IsNegative ? $"recebe {Currency(new Money(-amountDue.Amount))}" : Currency(amountDue);

    // "N2" instead of "C": "C" uses a non-breaking space after "R$", which looks odd when copied.
    private static string Currency(Money money) => $"R$ {money.Amount.ToString("N2", Brazil)}";
}
