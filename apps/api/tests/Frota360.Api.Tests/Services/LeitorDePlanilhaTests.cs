using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using System.IO.Compression;
using System.Text;
using Frota360.Application.UseCases.Importacoes;
using Frota360.Application.UseCases.Importacoes.Queries.GetModeloDeImportacao;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Infrastructure.Services;
using NSubstitute;

namespace Frota360.Api.Tests.Services
{
    public class LeitorDePlanilhaTests
    {
        private const string Planilha = "xl/worksheets/sheet1.xml";
        private const string Textos = "xl/sharedStrings.xml";

        private static Dictionary<string, string> Partes(string dados, string? textos = null, string pasta = "")
        {
            var partes = new Dictionary<string, string>
            {
                ["xl/workbook.xml"] =
                    $"""<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">{pasta}<sheets><sheet name="Dados" sheetId="1" r:id="rId1"/></sheets></workbook>""",
                ["xl/_rels/workbook.xml.rels"] =
                    """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Target="worksheets/sheet1.xml"/></Relationships>""",
                [Planilha] = $"<worksheet><sheetData>{dados}</sheetData></worksheet>"
            };
            if (textos is not null)
                partes[Textos] = textos;
            return partes;
        }

        private static byte[] Zipar(Dictionary<string, string> partes)
        {
            using var memoria = new MemoryStream();
            using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create))
            {
                foreach (var (nome, conteudo) in partes)
                {
                    using var parte = zip.CreateEntry(nome, CompressionLevel.SmallestSize).Open();
                    parte.Write(Encoding.UTF8.GetBytes(conteudo));
                }
            }
            return memoria.ToArray();
        }

        private static PlanilhaLida Ler(byte[] arquivo, int limite = 10) => new LeitorDePlanilha().Ler(arquivo, ["Dados"], limite);

        private static void DeveRecusar(byte[] arquivo, string trecho = "Não foi possível ler o arquivo")
            => Assert.Contains(trecho, Assert.Throws<PlanilhaInvalidaException>(() => Ler(arquivo)).Message);

        [Fact]
        public void Ler_DeveEntenderOsFormatosDeCelulaDoExcel()
        {
            var lida = Ler(Zipar(Partes(
                """
                <row r="1"><c r="A1" t="s"><v>0</v></c><c r="C1" t="inlineStr"><is><t>em linha</t></is></c></row>
                <row r="2"/>
                <row r="4"><c><v>52000.5</v></c><c t="str"><f>A1</f><v>calculado</v></c><c r="XFD4"><v>1</v></c></row>
                """,
                "<sst><si><r><t>partes </t></r><r><t>juntas</t></r><rPh><t>pronuncia</t></rPh></si></sst>",
                """<workbookPr date1904="1"/>""")));

            Assert.True(lida.DatasDesde1904);
            var linhas = Assert.Single(lida.Abas).Linhas;
            Assert.Equal([1, 4], linhas.Select(l => l.Numero));
            Assert.Equal(new CelulaLida("partes juntas"), linhas[0].Celulas[1]);
            Assert.Equal(new CelulaLida("em linha"), linhas[0].Celulas[3]);
            Assert.Equal(new CelulaLida("52000.5", Numerica: true), linhas[1].Celulas[1]);
            Assert.Equal(new CelulaLida("calculado", Formula: true), linhas[1].Celulas[2]);
            Assert.Equal(2, linhas[1].Celulas.Count);
        }

        [Fact]
        public void Ler_ArquivoQueNaoEPlanilha_DeveRecusar()
        {
            DeveRecusar([]);
            DeveRecusar(Encoding.UTF8.GetBytes("<html><script>alert(1)</script></html>"));
            DeveRecusar([0x50, 0x4B, 0x03, 0x04, 1, 2, 3]);
            DeveRecusar(Zipar(new() { ["leia-me.txt"] = "zip comum" }));
            DeveRecusar(Zipar(Partes("""<row><c t="s"><v>99</v></c></row>""")));
            DeveRecusar(Zipar(Partes("<row><c>")));
        }

        [Fact]
        public void Ler_ComMacro_DeveRecusar()
        {
            var partes = Partes("<row><c><v>1</v></c></row>");
            partes["xl/vbaProject.bin"] = "macro";
            DeveRecusar(Zipar(partes));
        }

        [Theory]
        [InlineData("xl/workbook.xml")]
        [InlineData("xl/_rels/workbook.xml.rels")]
        [InlineData(Textos)]
        [InlineData(Planilha)]
        public void Ler_ComEntidadeExterna_DeveRecusarEmQualquerParte(string parte)
        {
            var segredo = Path.GetTempFileName();
            try
            {
                File.WriteAllText(segredo, "SEGREDO");
                var partes = Partes("""<row><c t="s"><v>0</v></c></row>""", "<sst><si><t>x</t></si></sst>");
                partes[parte] = $"""<!DOCTYPE x [<!ENTITY e SYSTEM "{new Uri(segredo)}">]>{partes[parte].Replace("<t>x</t>", "<t>&e;</t>")}""";
                DeveRecusar(Zipar(partes));
            }
            finally
            {
                File.Delete(segredo);
            }
        }

        [Fact]
        public void Ler_ComExpansaoDeEntidades_DeveRecusar()
        {
            var partes = Partes("""<row><c t="s"><v>0</v></c></row>""",
                """<!DOCTYPE x [<!ENTITY a "aaaaaaaaaa"><!ENTITY b "&a;&a;&a;&a;&a;&a;&a;&a;"><!ENTITY c "&b;&b;&b;&b;&b;&b;&b;">]><sst><si><t>&c;</t></si></sst>""");
            DeveRecusar(Zipar(partes));
        }

        [Fact]
        public void Ler_BombaDeCompactacao_DevePararNoLimiteSemDescompactarTudo()
        {
            var bomba = Zipar(Partes($"<row><c><v>{new string('1', 100 * 1024 * 1024)}</v></c></row>"));
            Assert.True(bomba.Length < LayoutDaPlanilha.TamanhoMaximo);

            var antes = GC.GetAllocatedBytesForCurrentThread();
            DeveRecusar(bomba, "grande demais");
            Assert.True(GC.GetAllocatedBytesForCurrentThread() - antes < 60 * 1024 * 1024);
        }

        [Fact]
        public void Ler_ParteQueNinguemUsa_NaoDeveNemSerDescompactada()
        {
            var partes = Partes("<row><c><v>1</v></c></row>");
            partes["xl/media/imagem.bin"] = new string('x', 2 * LeitorDePlanilha.LimiteDescompactado);
            Assert.Single(Ler(Zipar(partes)).Abas);
        }

        [Fact]
        public void Ler_XmlAninhadoDemais_NaoDeveDerrubarOProcesso()
        {
            const int niveis = 200_000;
            var aninhado = string.Concat(Enumerable.Repeat("<a>", niveis)) + string.Concat(Enumerable.Repeat("</a>", niveis));
            var lida = Ler(Zipar(Partes($"<row><c>{aninhado}<v>1</v></c></row>")));
            Assert.Equal("1", lida.Abas[0].Linhas[0].Celulas[1].Texto);
        }

        [Fact]
        public void Ler_LinhasDemais_DeveRecusarEIgnorarAsVazias()
        {
            static string Linhas(int quantas) => string.Concat(Enumerable.Repeat("<row><c><v>1</v></c></row><row><c/></row>", quantas));

            Assert.Equal(11, Ler(Zipar(Partes(Linhas(11)))).Abas[0].Linhas.Count);
            DeveRecusar(Zipar(Partes(Linhas(12))), "passa de 10 linhas");
        }

        [Fact]
        public void Ler_FormatoEstrito_DeveAcharAAba()
        {
            var partes = Partes("<row><c><v>1</v></c></row>");
            partes["xl/workbook.xml"] = """<workbook xmlns:r="urn:outro-formato"><sheets><sheet name="Dados" sheetId="1" r:id="rId1"/></sheets></workbook>""";

            Assert.Single(Ler(Zipar(partes)).Abas[0].Linhas);
        }

        [Fact]
        public void Ler_CelulaEnorme_DeveCortarOTexto()
        {
            var lida = Ler(Zipar(Partes($"<row><c t=\"inlineStr\"><is><t>{new string('x', 50_000)}</t></is></c></row>")));
            Assert.Equal(1_000, lida.Abas[0].Linhas[0].Celulas[1].Texto.Length);
        }

        [Fact]
        public async Task Modelo_DeveTerAsAbasEOsTitulosQueALeituraEspera()
        {
            var tipos = Substitute.For<ITipoManutencaoRepository>();
            var usuario = Substitute.For<ICurrentUserService>();
            var categorias = Substitute.For<ICategoriaVeiculoRepository>();
            usuario.EmpresaId.Returns(1);
            categorias.GetAllAsync(1, true).Returns([new CategoriaVeiculo { Nome = "Carro" }]);
            tipos.GetAllAsync(1, true).Returns([
                new TipoManutencao { Nome = "Troca de óleo", IntervaloKm = 10_000, IntervaloMeses = 6 },
                new TipoManutencao { Nome = "Revisão", IntervaloKm = 20_000 },
                new TipoManutencao { Nome = "Extintor", IntervaloMeses = 12 },
                new TipoManutencao { Nome = "Bateria" }
            ]);

            var arquivo = await new GetModeloDeImportacaoHandler(new GeradorDePlanilha(), tipos, categorias, usuario).HandleAsync(new());
            var lida = new LeitorDePlanilha().Ler(arquivo.Conteudo, [.. LayoutDaPlanilha.Abas.Keys, LayoutDaPlanilha.LeiaAntes, LayoutDaPlanilha.ConsultaDeTipos, LayoutDaPlanilha.ConsultaDeCategorias], 100);

            foreach (var (nome, colunas) in LayoutDaPlanilha.Abas)
                Assert.Equal(colunas.Select(c => c.Titulo),
                    Assert.Single(lida.Abas.Single(a => a.Nome == nome).Linhas).Celulas.OrderBy(c => c.Key).Select(c => c.Value.Texto));

            var consulta = lida.Abas.Single(a => a.Nome == LayoutDaPlanilha.ConsultaDeTipos).Linhas.Skip(1);
            Assert.Equal(
                [("Troca de óleo", "Quilometragem prevista e Prazo"), ("Revisão", "Quilometragem prevista"), ("Extintor", "Prazo"), ("Bateria", "Quilometragem prevista, Prazo ou os dois")],
                consulta.Select(l => (l.Celulas[1].Texto, l.Celulas[4].Texto)));

            Assert.Equal("Carro", lida.Abas.Single(a => a.Nome == LayoutDaPlanilha.ConsultaDeCategorias).Linhas[1].Celulas[1].Texto);

            using var documento = SpreadsheetDocument.Open(new MemoryStream(arquivo.Conteudo), false);
            Assert.Empty(new OpenXmlValidator().Validate(documento));

            var nomes = documento.WorkbookPart!.Workbook!.Descendants<Sheet>().Select(f => f.Name!.Value!).ToList();
            Assert.Equal([LayoutDaPlanilha.LeiaAntes, .. LayoutDaPlanilha.Abas.Keys, LayoutDaPlanilha.ConsultaDeTipos, LayoutDaPlanilha.ConsultaDeCategorias], nomes);
            Assert.All(nomes, nome => Assert.True(nome.Length <= 31 && nome.IndexOfAny([':', '\\', '/', '?', '*', '[', ']']) < 0));
        }
    }
}
