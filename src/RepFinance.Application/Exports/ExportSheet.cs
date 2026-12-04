namespace RepFinance.Application.Exports;

public enum ExportCellStyle
{
    Plain,
    /// <summary>Bold, for header rows and block titles.</summary>
    Header,
    /// <summary>Number shown as "R$ 1.234,56".</summary>
    Money,
}

/// <summary>A cell to write: text, number or true/false (the spreadsheet's checkboxes).</summary>
public sealed record ExportCell(string? Text = null, decimal? Number = null, bool? Flag = null, ExportCellStyle Style = ExportCellStyle.Plain)
{
    public static readonly ExportCell Empty = new();
    public bool IsEmpty => Text is null && Number is null && Flag is null;

    public static ExportCell Of(string text, ExportCellStyle style = ExportCellStyle.Plain) => new(Text: text, Style: style);
    public static ExportCell Money(decimal value) => new(Number: value, Style: ExportCellStyle.Money);
    public static ExportCell MoneyOrEmpty(decimal value) => value == 0m ? Empty : Money(value);
    public static ExportCell Bool(bool value) => new(Flag: value);
}

/// <param name="ColumnWidths">Width of each column, in characters (optional).</param>
public sealed record ExportSheet(string Name, IReadOnlyList<IReadOnlyList<ExportCell>> Rows, IReadOnlyList<double>? ColumnWidths = null);

/// <summary>Writes sheets to an .xlsx file (implemented in Infrastructure, without third-party packages).</summary>
public interface ISpreadsheetWriter
{
    byte[] Write(IReadOnlyList<ExportSheet> sheets);
}
