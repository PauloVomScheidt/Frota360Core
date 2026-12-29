using System.Globalization;
using System.Text;
using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Frota360.Domain.Common;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Services;

namespace Frota360.Infrastructure.Services
{
    /// <summary>
    /// Escreve o .xlsx em fluxo, com <see cref="OpenXmlWriter"/>: montar a árvore de células inteira
    /// custaria várias vezes a memória do arquivo, e a API roda com limite apertado em produção.
    /// </summary>
    public class GeradorDePlanilha : IGeradorDePlanilha
    {
        private const uint EstiloCabecalho = 1;
        private const uint FormatoMoedaId = 164;
        private const uint FormatoDecimalId = 165;

        // Embutidos do Excel: 3 é #,##0; 14 é a data curta no idioma de quem abre.
        private const uint FormatoInteiroId = 3;
        private const uint FormatoDataId = 14;

        public byte[] Gerar<T>(string aba, IReadOnlyList<ColunaPlanilha<T>> colunas, IReadOnlyCollection<T> linhas)
            => Gerar([(aba, parte => EscreverPlanilha(parte, colunas, linhas))]);

        public byte[] Gerar(IReadOnlyList<AbaDePlanilha> abas)
            => Gerar([.. abas.Select(a => (a.Nome, (Action<WorksheetPart>)(parte => EscreverPlanilha(parte, a.Colunas, a.Linhas, a.CorDaGuia))))]);

        private static byte[] Gerar(IReadOnlyList<(string Nome, Action<WorksheetPart> Escrever)> abas)
        {
            using var memoria = new MemoryStream();

            using (var documento = SpreadsheetDocument.Create(memoria, SpreadsheetDocumentType.Workbook))
            {
                var pasta = documento.AddWorkbookPart();
                pasta.AddNewPart<WorkbookStylesPart>().Stylesheet = Estilos();

                var folhas = new Sheets();
                foreach (var (nome, escrever) in abas)
                {
                    var planilha = pasta.AddNewPart<WorksheetPart>();
                    escrever(planilha);
                    folhas.Append(new Sheet { Name = nome, SheetId = (uint)folhas.ChildElements.Count + 1, Id = pasta.GetIdOfPart(planilha) });
                }

                pasta.Workbook = new Workbook(folhas);
            }

            return memoria.ToArray();
        }

        private static void EscreverPlanilha<T>(WorksheetPart parte, IReadOnlyList<ColunaPlanilha<T>> colunas,
            IReadOnlyCollection<T> linhas, string? corDaGuia = null)
        {
            using var escritor = OpenXmlWriter.Create(parte);

            escritor.WriteStartElement(new Worksheet());
            if (corDaGuia is not null)
                escritor.WriteElement(new SheetProperties(new TabColor { Rgb = corDaGuia }));
            escritor.WriteElement(new SheetViews(new SheetView(
                new Pane { VerticalSplit = 1, TopLeftCell = "A2", ActivePane = PaneValues.BottomLeft, State = PaneStateValues.Frozen })
            { WorkbookViewId = 0 }));
            escritor.WriteElement(new Columns(colunas.Select((c, i) => new Column
            {
                Min = (uint)i + 1,
                Max = (uint)i + 1,
                Width = c.Largura,
                Style = (uint)c.Formato + 2,
                CustomWidth = true
            })));

            escritor.WriteStartElement(new SheetData());

            escritor.WriteElement(new Row(colunas.Select(c => CelulaDeTexto(c.Titulo, EstiloCabecalho))));

            foreach (var linha in linhas)
            {
                escritor.WriteStartElement(new Row());
                foreach (var coluna in colunas)
                    escritor.WriteElement(Celula(coluna.Formato, coluna.Valor(linha)));
                escritor.WriteEndElement();
            }

            escritor.WriteEndElement();
            escritor.WriteElement(new AutoFilter { Reference = $"A1:{LetraDaColuna(colunas.Count)}{linhas.Count + 1}" });
            escritor.WriteEndElement();
        }

        private static Cell Celula(FormatoDeCelula formato, object? valor)
        {
            var estilo = (uint)formato + 2;

            return valor switch
            {
                null => new Cell { StyleIndex = estilo },
                DateTime data => CelulaNumerica(data.ToOADate(), estilo),
                IFormattable numero when formato != FormatoDeCelula.Texto => CelulaNumerica(numero, estilo),
                _ => CelulaDeTexto(valor.ToString() ?? string.Empty, estilo)
            };
        }

        private static Cell CelulaNumerica(IFormattable numero, uint estilo) => new()
        {
            StyleIndex = estilo,
            CellValue = new CellValue(numero.ToString(null, CultureInfo.InvariantCulture))
        };

        // Texto inline nunca é avaliado como fórmula, então uma observação que comece com "="
        // chega ao Excel como texto.
        private static Cell CelulaDeTexto(string texto, uint estilo) => new()
        {
            StyleIndex = estilo,
            DataType = CellValues.InlineString,
            InlineString = new InlineString(new Text(SemCaracterInvalido(texto)) { Space = SpaceProcessingModeValues.Preserve })
        };

        /// <summary>Caractere de controle colado num campo livre derrubaria a geração inteira.</summary>
        private static string SemCaracterInvalido(string texto)
        {
            var limpo = new StringBuilder(texto.Length);

            for (var i = 0; i < texto.Length; i++)
            {
                if (XmlConvert.IsXmlChar(texto[i]))
                    limpo.Append(texto[i]);
                else if (i + 1 < texto.Length && XmlConvert.IsXmlSurrogatePair(texto[i + 1], texto[i]))
                    limpo.Append(texto[i]).Append(texto[++i]);
            }

            return limpo.ToString();
        }

        private static string LetraDaColuna(int numero)
        {
            var letras = string.Empty;

            for (; numero > 0; numero = (numero - 1) / 26)
                letras = (char)('A' + (numero - 1) % 26) + letras;

            return letras;
        }

        /// <summary>Depois do padrão e do cabeçalho, os estilos seguem a ordem de <see cref="FormatoDeCelula"/>.</summary>
        private static Stylesheet Estilos() => new(
            new NumberingFormats(
                new NumberingFormat { NumberFormatId = FormatoMoedaId, FormatCode = "\"R$\" #,##0.00" },
                new NumberingFormat { NumberFormatId = FormatoDecimalId, FormatCode = "#,##0.000" }),
            new Fonts(new Font(), new Font(new Bold())),
            new Fills(
                new Fill(new PatternFill { PatternType = PatternValues.None }),
                new Fill(new PatternFill { PatternType = PatternValues.Gray125 })),
            new Borders(new Border()),
            new CellFormats(
                new CellFormat(),
                new CellFormat { FontId = 1, ApplyFont = true },
                new CellFormat(),
                ComFormato(FormatoInteiroId),
                ComFormato(FormatoDecimalId),
                ComFormato(FormatoMoedaId),
                ComFormato(FormatoDataId)));

        private static CellFormat ComFormato(uint id) => new() { NumberFormatId = id, ApplyNumberFormat = true };
    }
}
