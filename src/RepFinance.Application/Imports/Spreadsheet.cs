namespace RepFinance.Application.Imports;

/// <summary>A cell as stored in the file: numbers come as numbers (currency cells), everything else as text.</summary>
public sealed record SpreadsheetCell(string Text, decimal? Number)
{
    public static readonly SpreadsheetCell Empty = new(string.Empty, null);
    public bool IsEmpty => Number is null && string.IsNullOrWhiteSpace(Text);
}

public sealed record SpreadsheetSheet(string Name, IReadOnlyList<IReadOnlyList<SpreadsheetCell>> Rows)
{
    public SpreadsheetCell Cell(int row, int column) =>
        row < Rows.Count && column < Rows[row].Count ? Rows[row][column] : SpreadsheetCell.Empty;
}

/// <summary>Reads the sheets of an .xlsx file (implemented in Infrastructure, without third-party packages).</summary>
public interface ISpreadsheetReader
{
    IReadOnlyList<SpreadsheetSheet> Read(Stream content);
}
