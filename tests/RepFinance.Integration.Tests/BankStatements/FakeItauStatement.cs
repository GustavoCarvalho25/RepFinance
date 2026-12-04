using RepFinance.Infrastructure.BankStatements;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace RepFinance.Integration.Tests.BankStatements;

/// <summary>
/// A FICTIONAL statement with the same layout as the Itaú PDF (column positions measured on a real one).
/// Never commit a real statement: it has CPF, account number and other people's names.
///
/// Expected transactions (6 on page 1 + 1 on page 2):
///   01/12/2026 PIX ENVIADO                FULANO DE TAL SOBRENOME          -600,00
///   29/11/2026 PAGAMENTO DE PIX QR CODE   LOJA EXEMPLO                     -377,67  (value 1pt above the date)
///   17/11/2026 PAGAMENTO DE BOLETO        COMPANHIA SANEAMENTO DE CIDADE   -519,02
///   10/11/2026 PIX RECEBIDO               CICLANO BELTRANO                  545,09
///   10/11/2026 RENDIMENTOS                REND PAGO APLIC AUT MAIS            0,03
///   05/11/2026 PIX ENVIADO                VIGIA DA RUA                      -50,00
///   02/11/2026 PAGAMENTO DE BOLETO        IMOBILIARIA EXEMPLO            -3.203,72  (page 2)
/// Balance-only rows and everything after "Posicao consolidada" must be ignored.
/// </summary>
public static class FakeItauStatement
{
    private const double DateX = 37, TypeX = 94, DescriptionX = 241, ValueX = 405, BalanceX = 481;

    /// <summary>(page, top, x, text) — "top" is the distance from the top of the page.</summary>
    public static IReadOnlyList<(int Page, double Top, double X, string Text)> Texts { get; } =
    [
        (1, 300, DateX, "Periodo de visualizacao: 04/10/2026 ate 03/12/2026"),
        (1, 386, DateX, "Data"), (1, 386, TypeX, "Lancamentos"), (1, 386, DescriptionX, "Descricao"), (1, 386, 392, "Valor (R$)"), (1, 386, 471, "Saldo (R$)"),

        (1, 412, BalanceX, "1.240,97"), (1, 413, DateX, "01/12/2026"),

        (1, 475, DateX, "01/12/2026"), (1, 475, ValueX, "-600,00"),
        (1, 476, TypeX, "PIX ENVIADO"), (1, 476, DescriptionX, "FULANO DE TAL"),
        (1, 491, DescriptionX, "SOBRENOME"),

        (1, 520, ValueX, "-377,67"),
        (1, 521, DateX, "29/11/2026"), (1, 521, TypeX, "PAGAMENTO DE PIX QR"), (1, 521, DescriptionX, "LOJA EXEMPLO"),
        (1, 536, TypeX, "CODE"),

        (1, 560, DateX, "17/11/2026"), (1, 560, TypeX, "PAGAMENTO DE BOLETO"), (1, 560, DescriptionX, "COMPANHIA SANEAMENTO"), (1, 560, ValueX, "-519,02"),
        (1, 575, DescriptionX, "DE CIDADE"),

        (1, 600, DateX, "10/11/2026"), (1, 600, TypeX, "PIX RECEBIDO"), (1, 600, DescriptionX, "CICLANO BELTRANO"), (1, 600, ValueX, "545,09"),

        (1, 640, DateX, "10/11/2026"), (1, 640, TypeX, "RENDIMENTOS"), (1, 640, DescriptionX, "REND PAGO APLIC AUT"), (1, 640, ValueX, "0,03"),
        (1, 655, DescriptionX, "MAIS"),

        (1, 680, DateX, "05/11/2026"), (1, 680, TypeX, "PIX ENVIADO"), (1, 680, DescriptionX, "VIGIA DA RUA"), (1, 680, ValueX, "-50,00"),

        (2, 43, DateX, "Data"), (2, 43, TypeX, "Lancamentos"), (2, 43, DescriptionX, "Descricao"), (2, 43, 392, "Valor (R$)"), (2, 43, 471, "Saldo (R$)"),
        (2, 70, DateX, "02/11/2026"), (2, 70, TypeX, "PAGAMENTO DE BOLETO"), (2, 70, DescriptionX, "IMOBILIARIA EXEMPLO"), (2, 70, 395, "-3.203,72"),
        (2, 110, DateX, "01/11/2026"), (2, 110, BalanceX, "983,39"),

        (2, 200, DateX, "Posicao consolidada"),
        (2, 220, DateX, "30/10/2026"), (2, 220, TypeX, "NAO E LANCAMENTO"), (2, 220, ValueX, "-1,00"),
    ];

    /// <summary>The same texts as words with positions (what PdfPig would extract), for the pure parser tests.</summary>
    public static IReadOnlyList<StatementWord> Words() =>
        Texts.SelectMany(t => SplitIntoWords(t.Page, t.Top, t.X, t.Text)).ToList();

    /// <summary>A real PDF file with the texts, to test the PdfPig-based reader end to end.</summary>
    public static byte[] BuildPdf()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);

        foreach (var pageTexts in Texts.GroupBy(t => t.Page).OrderBy(g => g.Key))
        {
            var page = builder.AddPage(PageSize.A4);
            var height = page.PageSize.Height;

            foreach (var (_, top, x, text) in pageTexts)
                page.AddText(text, 8, new PdfPoint(x, height - top - 8), font); // baseline ≈ top + font size
        }

        return builder.Build();
    }

    private static IEnumerable<StatementWord> SplitIntoWords(int page, double top, double x, string text)
    {
        foreach (var word in text.Split(' '))
        {
            yield return new StatementWord(page, word, x, top);
            x += (word.Length * 4.5) + 3; // roughly Helvetica 8pt
        }
    }
}
