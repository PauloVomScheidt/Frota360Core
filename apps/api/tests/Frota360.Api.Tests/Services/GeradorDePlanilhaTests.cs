using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using Frota360.Domain.Common;
using Frota360.Domain.Enums;
using Frota360.Infrastructure.Services;

namespace Frota360.Api.Tests.Services
{
    public class GeradorDePlanilhaTests
    {
        private sealed record Linha(string? Texto, int? Inteiro, decimal? Moeda, DateTime? Data);

        private static readonly ColunaPlanilha<Linha>[] Colunas =
        [
            new("Texto", FormatoDeCelula.Texto, l => l.Texto),
            new("Inteiro", FormatoDeCelula.Inteiro, l => l.Inteiro),
            new("Moeda", FormatoDeCelula.Moeda, l => l.Moeda),
            new("Data", FormatoDeCelula.Data, l => l.Data)
        ];

        private static List<Cell[]> Ler(byte[] arquivo)
        {
            using var documento = SpreadsheetDocument.Open(new MemoryStream(arquivo), isEditable: false);
            Assert.Empty(new OpenXmlValidator().Validate(documento).Select(e => $"{e.Path?.XPath}: {e.Description}"));

            return [.. documento.WorkbookPart!.WorksheetParts.Single().Worksheet!
                .Descendants<Row>().Select(r => r.Elements<Cell>().ToArray())];
        }

        [Fact]
        public void Gerar_DeveProduzirXlsxValidoComTiposDeVerdade()
        {
            var linhas = Ler(new GeradorDePlanilha().Gerar("Despesas", Colunas,
                [new Linha("Pedágio", 1_500, 12.5m, new DateTime(2026, 12, 23))]));

            Assert.Equal(["Texto", "Inteiro", "Moeda", "Data"], linhas[0].Select(c => c.InnerText));
            Assert.Equal("Pedágio", linhas[1][0].InnerText);
            Assert.Equal("1500", linhas[1][1].CellValue!.Text);
            Assert.Equal("12.5", linhas[1][2].CellValue!.Text);
            Assert.Equal(new DateTime(2026, 12, 23), DateTime.FromOADate(double.Parse(linhas[1][3].CellValue!.Text)));
            Assert.All(linhas[1].Skip(1), c => Assert.Null(c.DataType));
        }

        [Fact]
        public void Gerar_SemLinhasOuComValorNulo_DeveContinuarValido()
        {
            Assert.Single(Ler(new GeradorDePlanilha().Gerar("Vazia", Colunas, [])));

            var linhas = Ler(new GeradorDePlanilha().Gerar("Nulos", Colunas, [new Linha(null, null, null, null)]));
            Assert.All(linhas[1], c => Assert.Equal(string.Empty, c.InnerText));
        }

        [Fact]
        public void Gerar_TextoLivre_NaoDeveVirarFormulaNemDerrubarOArquivo()
        {
            var linhas = Ler(new GeradorDePlanilha().Gerar("Texto", Colunas,
                [new Linha("=1+1", null, null, null), new Linha("a\u0001b \U0001F69A <&>", null, null, null)]));

            Assert.Null(linhas[1][0].CellFormula);
            Assert.Equal("=1+1", linhas[1][0].InnerText);
            Assert.Equal("ab \U0001F69A <&>", linhas[2][0].InnerText);
        }
    }
}
