using RepFinance.Application.Payments;

namespace RepFinance.Api.Tests.Application;

/// <summary>"Pix copia e cola" (BR Code) built field by field, with the CRC the bank apps check.</summary>
public class PixCodeTests
{
    [Fact]
    public void Crc16_IsTheCcittFalseVariant() =>
        PixCode.Crc16("123456789").Should().Be(0x29B1); // the standard check value of CRC-16/CCITT-FALSE

    [Fact]
    public void Build_LaysOutTheFieldsOfAStaticPixWithAmount()
    {
        // Act
        var code = PixCode.Build("ana@exemplo.com", "Ana Souza", "São Paulo", 123.45m, PixCode.TxidFor("2026-11", "Ana"));

        // Assert
        code.Should().StartWith("000201");
        code.Should().Contain("26370014br.gov.bcb.pix0115ana@exemplo.com"); // merchant account: GUI + key
        code.Should().Contain("52040000" + "5303986" + "5406123.45" + "5802BR");
        code.Should().Contain("5909ANA SOUZA" + "6009SAO PAULO"); // no accents, upper case
        code.Should().Contain("62110507" + "2611ANA"); // txid: month + name
        code[^8..^4].Should().Be("6304");
        code[^4..].Should().Be(PixCode.Crc16(code[..^4]).ToString("X4"));
    }

    [Fact]
    public void LongNames_AreCutToWhatTheBanksAccept()
    {
        var code = PixCode.Build("+5511999999999", "Associação dos Moradores da República", "Presidente Prudente", 10m, "x");

        code.Should().Contain("5924ASSOCIACAO DOS MORADORES6015"); // cut at 25 characters (then the trailing space goes)
        code.Should().Contain("6015PRESIDENTE PRUD"); // 15 characters
    }
}
