using System.Globalization;
using System.Text;
using RepFinance.Domain.Entities;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.BillingPeriods;

/// <summary>
/// Builds the text posted in the house's WhatsApp group: the month, the total and what each one pays.
/// *text* is bold in WhatsApp. Details (fines, reimbursements, discounts) and the Pix stay in each resident's
/// page in the app, so the group message only links there.
/// A negative amount means the resident spent more for the house than their own rent:
/// the house pays them back, so the line says "recebe" instead of showing a negative value.
/// </summary>
public static class WhatsAppMessageFormatter
{
    private static readonly CultureInfo Brazil = CultureInfo.GetCultureInfo("pt-BR");

    /// <param name="hasPix">The treasurer set the house's Pix, so each resident's page has a QR Code with the exact amount.</param>
    /// <param name="appUrl">Where residents see their own bill (the "Minha conta" page); null leaves the link out.</param>
    public static string Format(
        ReferenceMonth month, Money totalExpenses, IEnumerable<ResidentStatement> statements,
        bool hasPix = false, string? appUrl = null)
    {
        var builder = new StringBuilder()
            .AppendLine($"*Aluguel {month.Month:D2}/{month.Year}* 🏠")
            .AppendLine()
            .AppendLine($"Total das contas: {Currency(totalExpenses)}")
            .AppendLine();

        foreach (var statement in statements.OrderBy(s => s.ResidentName, StringComparer.Create(Brazil, ignoreCase: true)))
            builder.AppendLine($"• {statement.ResidentName}: {Amount(statement.AmountDue)}");

        builder.AppendLine()
            .AppendLine(hasPix
                ? "Os detalhes de cada um e o Pix com QR Code e o valor exato estão no Divo. É só entrar e pagar:"
                : "Os detalhes de cada um estão no Divo:");
        if (appUrl is not null)
            builder.AppendLine(appUrl);

        return builder.ToString().TrimEnd();
    }

    private static string Amount(Money amountDue) =>
        amountDue.IsNegative ? $"recebe {Currency(new Money(-amountDue.Amount))}" : Currency(amountDue);

    // "N2" instead of "C": "C" uses a non-breaking space after "R$", which looks odd when copied.
    private static string Currency(Money money) => $"R$ {money.Amount.ToString("N2", Brazil)}";
}
