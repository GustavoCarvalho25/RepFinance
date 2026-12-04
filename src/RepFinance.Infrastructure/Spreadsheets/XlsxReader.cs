using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using RepFinance.Application.Imports;

namespace RepFinance.Infrastructure.Spreadsheets;

/// <summary>
/// Reads cell values from an .xlsx file. An .xlsx is a zip of XML files:
///   xl/workbook.xml           → sheet names and their relationship ids
///   xl/_rels/workbook.xml.rels → which file each relationship id points to
///   xl/sharedStrings.xml      → texts are stored once and referenced by index
///   xl/worksheets/sheetN.xml  → the cells (formulas keep their last calculated value in &lt;v&gt;)
/// Only values are read (no styles, no formulas), which is all the import needs, so no package is required.
/// </summary>
internal sealed class XlsxReader : ISpreadsheetReader
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";

    public IReadOnlyList<SpreadsheetSheet> Read(Stream content)
    {
        using var buffer = new MemoryStream();
        content.CopyTo(buffer);
        buffer.Position = 0;

        using var zip = new ZipArchive(buffer, ZipArchiveMode.Read);

        var sharedStrings = ReadSharedStrings(zip);
        var targets = Load(zip, "xl/_rels/workbook.xml.rels")?.Root?
            .Elements(PackageRelationships + "Relationship")
            .ToDictionary(r => (string)r.Attribute("Id")!, r => (string)r.Attribute("Target")!)
            ?? new Dictionary<string, string>();

        var workbook = Load(zip, "xl/workbook.xml") ?? throw new InvalidDataException("xl/workbook.xml not found.");

        return workbook.Root!
            .Element(Main + "sheets")!
            .Elements(Main + "sheet")
            .Select(sheet =>
            {
                var name = (string)sheet.Attribute("name")!;
                var target = targets.GetValueOrDefault((string)sheet.Attribute(Relationships + "id")!) ?? string.Empty;
                var path = target.StartsWith('/') ? target.TrimStart('/') : $"xl/{target}";
                return new SpreadsheetSheet(name, ReadRows(Load(zip, path), sharedStrings));
            })
            .ToList();
    }

    private static List<string> ReadSharedStrings(ZipArchive zip) =>
        Load(zip, "xl/sharedStrings.xml")?.Root?
            .Elements(Main + "si")
            .Select(si => string.Concat(si.Descendants(Main + "t").Select(t => t.Value)))
            .ToList()
        ?? new List<string>();

    private static List<IReadOnlyList<SpreadsheetCell>> ReadRows(XDocument? sheet, List<string> sharedStrings)
    {
        var rows = new List<IReadOnlyList<SpreadsheetCell>>();
        var data = sheet?.Root?.Element(Main + "sheetData");
        if (data is null)
            return rows;

        foreach (var row in data.Elements(Main + "row"))
        {
            var rowIndex = int.Parse((string)row.Attribute("r")!, CultureInfo.InvariantCulture) - 1;
            while (rows.Count <= rowIndex)
                rows.Add(new List<SpreadsheetCell>());

            var cells = (List<SpreadsheetCell>)rows[rowIndex];
            foreach (var cell in row.Elements(Main + "c"))
            {
                var column = ColumnIndex((string)cell.Attribute("r")!);
                while (cells.Count <= column)
                    cells.Add(SpreadsheetCell.Empty);

                cells[column] = ReadCell(cell, sharedStrings);
            }
        }

        return rows;
    }

    private static SpreadsheetCell ReadCell(XElement cell, List<string> sharedStrings)
    {
        var type = (string?)cell.Attribute("t");
        var value = cell.Element(Main + "v")?.Value;

        switch (type)
        {
            case "s" when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) && index < sharedStrings.Count:
                return new SpreadsheetCell(sharedStrings[index], null);
            case "inlineStr":
                return new SpreadsheetCell(string.Concat(cell.Descendants(Main + "t").Select(t => t.Value)), null);
            case "str" or "e":
                return new SpreadsheetCell(value ?? string.Empty, null);
            case "b":
                return new SpreadsheetCell(value == "1" ? "TRUE" : "FALSE", null);
        }

        return decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? new SpreadsheetCell(number.ToString(CultureInfo.InvariantCulture), number)
            : new SpreadsheetCell(value ?? string.Empty, null);
    }

    /// <summary>"B3" → 1, "AA10" → 26.</summary>
    internal static int ColumnIndex(string reference)
    {
        var index = 0;
        foreach (var character in reference.TakeWhile(char.IsLetter))
            index = (index * 26) + (char.ToUpperInvariant(character) - 'A' + 1);
        return index - 1;
    }

    private static XDocument? Load(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path);
        if (entry is null)
            return null;

        using var stream = entry.Open();
        return XDocument.Load(stream);
    }
}
