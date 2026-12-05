using System.Globalization;
using System.Text;

namespace RepFinance.Application.Payments;

/// <summary>
/// "Pix copia e cola" (the Central Bank's BR Code, EMV QR format) for a static Pix with a fixed amount.
/// Any bank app reads it; no bank account integration is needed. Each field is ID + 2-digit length + value:
/// <code>
///   00 payload format "01" · 26 merchant account (00 "br.gov.bcb.pix", 01 key) · 52 "0000" · 53 "986" (BRL)
///   54 amount · 58 "BR" · 59 receiver name (≤25) · 60 city (≤15) · 62 additional data (05 txid ≤25) · 63 CRC16
/// </code>
/// </summary>
public static class PixCode
{
    public static string Build(string key, string receiverName, string city, decimal amount, string txid)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "A Pix amount must be positive.");

        var account = Field("00", "br.gov.bcb.pix") + Field("01", key.Trim());
        var payload = new StringBuilder()
            .Append(Field("00", "01"))
            .Append(Field("26", account))
            .Append(Field("52", "0000"))
            .Append(Field("53", "986"))
            .Append(Field("54", amount.ToString("0.00", CultureInfo.InvariantCulture)))
            .Append(Field("58", "BR"))
            .Append(Field("59", Clean(receiverName, 25, "RECEBEDOR")))
            .Append(Field("60", Clean(city, 15, "BRASIL")))
            .Append(Field("62", Field("05", Txid(txid))))
            .Append("6304") // CRC field id + length; the CRC covers everything up to here
            .ToString();

        return payload + Crc16(payload).ToString("X4", CultureInfo.InvariantCulture);
    }

    /// <summary>"2611" + resident name, letters and digits only (what the txid accepts), up to 25 characters.</summary>
    public static string TxidFor(string referenceMonth, string residentName) =>
        Txid($"{referenceMonth.Replace("-", "")[2..]}{residentName}");

    private static string Field(string id, string value) =>
        $"{id}{value.Length.ToString("00", CultureInfo.InvariantCulture)}{value}";

    private static string Txid(string value)
    {
        var clean = new string(Ascii(value).Where(char.IsAsciiLetterOrDigit).ToArray()).ToUpperInvariant();
        return clean.Length == 0 ? "***" : clean.Length > 25 ? clean[..25] : clean;
    }

    /// <summary>Names and cities go without accents (some bank apps reject them) and within the size limit.</summary>
    private static string Clean(string value, int max, string fallback)
    {
        var clean = Ascii(value).Trim().ToUpperInvariant();
        if (clean.Length == 0) clean = fallback;
        return clean.Length > max ? clean[..max].TrimEnd() : clean;
    }

    private static string Ascii(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (ch < 128) builder.Append(ch);
        }
        return builder.ToString();
    }

    /// <summary>CRC-16/CCITT-FALSE (polynomial 0x1021, start 0xFFFF), as the BR Code specification requires.</summary>
    public static ushort Crc16(string text)
    {
        ushort crc = 0xFFFF;
        foreach (var b in Encoding.UTF8.GetBytes(text))
        {
            crc ^= (ushort)(b << 8);
            for (var i = 0; i < 8; i++)
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
        }
        return crc;
    }
}
