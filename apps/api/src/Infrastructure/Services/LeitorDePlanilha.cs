using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Services;

namespace Frota360.Infrastructure.Services
{
    /// <summary>
    /// O arquivo vem de fora, então nada nele é confiável: só as partes necessárias são descompactadas,
    /// contra um teto medido durante a leitura (o tamanho declarado no zip pode mentir), e o XML é lido
    /// em fluxo, sem DTD. O Open XML SDK fica de fora daqui porque monta a árvore por recursão, e um XML
    /// aninhado demais derrubaria o processo.
    /// </summary>
    public class LeitorDePlanilha : ILeitorDePlanilha
    {
        public const int LimiteDescompactado = 10 * 1024 * 1024;
        private const int LimiteDeColunas = 30;
        private const int LimiteDeCaracteres = 1_000;

        public PlanilhaLida Ler(byte[] conteudo, IReadOnlyCollection<string> abas, int limiteDeLinhas)
        {
            try
            {
                using var zip = new ZipArchive(new MemoryStream(conteudo, writable: false), ZipArchiveMode.Read);

                if (zip.Entries.Any(e => e.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase)))
                    throw PlanilhaInvalidaException.NaoReconhecida();

                var pacote = new Pacote(zip);
                var (declaradas, desde1904) = LerPasta(pacote);
                var relacoes = LerRelacoes(pacote);
                var textos = LerTextosCompartilhados(pacote);

                var lidas = new List<AbaLida>();
                foreach (var nome in abas)
                {
                    var declarada = declaradas.Find(a => NomeDeAba(a.Nome) == NomeDeAba(nome));
                    if (declarada is null)
                        continue;

                    if (!relacoes.TryGetValue(declarada.RelacaoId, out var caminho))
                        throw PlanilhaInvalidaException.NaoReconhecida();

                    lidas.Add(new AbaLida(nome, LerLinhas(pacote, caminho, nome, textos, limiteDeLinhas)));
                }

                return new PlanilhaLida(lidas, desde1904);
            }
            catch (Exception ex) when (ex is not PlanilhaInvalidaException)
            {
                throw PlanilhaInvalidaException.NaoReconhecida();
            }
        }

        private sealed record AbaDeclarada(string Nome, string RelacaoId);

        private static string NomeDeAba(string nome) => nome.Trim().ToUpperInvariant();

        private static (List<AbaDeclarada> Abas, bool Desde1904) LerPasta(Pacote pacote)
        {
            using var xml = pacote.Abrir("xl/workbook.xml") ?? throw PlanilhaInvalidaException.NaoReconhecida();
            var abas = new List<AbaDeclarada>();
            var desde1904 = false;

            while (xml.Read())
            {
                if (xml.NodeType != XmlNodeType.Element)
                    continue;

                if (xml.LocalName == "workbookPr")
                    desde1904 = xml.GetAttribute("date1904") is "1" or "true";
                else if (xml.LocalName == "sheet")
                    abas.Add(new AbaDeclarada(
                        xml.GetAttribute("name") ?? string.Empty,
                        LerRelacaoId(xml)));
            }

            return (abas, desde1904);
        }

        /// <summary>O namespace do <c>r:id</c> varia entre o formato comum e o estrito, então vale o nome local.</summary>
        private static string LerRelacaoId(XmlReader xml)
        {
            var id = string.Empty;

            while (xml.MoveToNextAttribute())
                if (xml.LocalName == "id" && xml.NamespaceURI.Length > 0)
                    id = xml.Value;

            xml.MoveToElement();
            return id;
        }

        private static Dictionary<string, string> LerRelacoes(Pacote pacote)
        {
            using var xml = pacote.Abrir("xl/_rels/workbook.xml.rels") ?? throw PlanilhaInvalidaException.NaoReconhecida();
            var relacoes = new Dictionary<string, string>();

            while (xml.Read())
            {
                if (xml.NodeType != XmlNodeType.Element || xml.LocalName != "Relationship" || xml.GetAttribute("TargetMode") == "External")
                    continue;

                var destino = xml.GetAttribute("Target") ?? string.Empty;
                relacoes[xml.GetAttribute("Id") ?? string.Empty] = destino.StartsWith('/') ? destino[1..] : $"xl/{destino}";
            }

            return relacoes;
        }

        private static List<string> LerTextosCompartilhados(Pacote pacote)
        {
            using var xml = pacote.Abrir("xl/sharedStrings.xml");
            var textos = new List<string>();

            while (xml is not null && xml.Read())
            {
                if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "si")
                    textos.Add(LerTexto(xml, "si"));
            }

            return textos;
        }

        /// <summary>Junta os trechos <c>t</c> até o fim do elemento atual. <c>rPh</c> é a pronúncia do japonês, não o texto.</summary>
        private static string LerTexto(XmlReader xml, string elemento)
        {
            if (xml.IsEmptyElement)
                return string.Empty;

            var texto = new StringBuilder();
            var profundidade = xml.Depth;
            var (emTexto, emPronuncia) = (false, false);

            while (xml.Read() && !(xml.NodeType == XmlNodeType.EndElement && xml.LocalName == elemento && xml.Depth == profundidade))
            {
                if (xml.LocalName == "rPh")
                    emPronuncia = xml.NodeType == XmlNodeType.Element && !xml.IsEmptyElement;
                else if (xml.LocalName == "t")
                    emTexto = xml.NodeType == XmlNodeType.Element && !xml.IsEmptyElement;
                else if (emTexto && !emPronuncia && EhTexto(xml))
                    Acrescentar(texto, xml.Value);
            }

            return texto.ToString();
        }

        private static List<LinhaLida> LerLinhas(Pacote pacote, string caminho, string aba, List<string> textos, int limiteDeLinhas)
        {
            using var xml = pacote.Abrir(caminho) ?? throw PlanilhaInvalidaException.NaoReconhecida();
            var linhas = new List<LinhaLida>();
            var celulas = new Dictionary<int, CelulaLida>();
            var (numero, coluna) = (0, 0);

            while (xml.Read())
            {
                if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "row")
                {
                    numero = int.TryParse(xml.GetAttribute("r"), NumberStyles.None, CultureInfo.InvariantCulture, out var r) ? r : numero + 1;
                    (coluna, celulas) = (0, []);
                }
                else if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "c")
                {
                    coluna = NumeroDaColuna(xml.GetAttribute("r")) ?? coluna + 1;
                    var celula = LerCelula(xml, textos);

                    if (coluna <= LimiteDeColunas && (celula.Formula || !string.IsNullOrWhiteSpace(celula.Texto)))
                        celulas[coluna] = celula;
                }
                else if (xml.NodeType == XmlNodeType.EndElement && xml.LocalName == "row" && celulas.Count > 0)
                {
                    // O cabeçalho não conta para o limite.
                    if (linhas.Count > limiteDeLinhas)
                        throw new PlanilhaInvalidaException(
                            $"A aba \"{aba}\" passa de {limiteDeLinhas.ToString("N0", CultureInfo.GetCultureInfo("pt-BR"))} linhas. Divida a planilha em partes.");

                    linhas.Add(new LinhaLida(numero, celulas));
                }
            }

            return linhas;
        }

        private static CelulaLida LerCelula(XmlReader xml, List<string> textos)
        {
            var tipo = xml.GetAttribute("t") ?? "n";

            if (xml.IsEmptyElement)
                return new CelulaLida(string.Empty);

            var valor = new StringBuilder();
            var profundidade = xml.Depth;
            var (formula, emValor) = (false, false);

            while (xml.Read() && !(xml.NodeType == XmlNodeType.EndElement && xml.LocalName == "c" && xml.Depth == profundidade))
            {
                if (xml.LocalName == "f")
                    formula = true;
                else if (xml.LocalName == "v")
                    emValor = xml.NodeType == XmlNodeType.Element && !xml.IsEmptyElement;
                else if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "is")
                    Acrescentar(valor, LerTexto(xml, "is"));
                else if (emValor && EhTexto(xml))
                    Acrescentar(valor, xml.Value);
            }

            if (tipo == "s")
                return new CelulaLida(textos[int.Parse(valor.ToString(), NumberStyles.None, CultureInfo.InvariantCulture)].Trim(), Formula: formula);

            return new CelulaLida(valor.ToString().Trim(), Numerica: tipo == "n", Formula: formula);
        }

        private static bool EhTexto(XmlReader xml)
            => xml.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace;

        // Corta em vez de recusar: passa do máximo de qualquer campo, e o erro sai na linha certa.
        private static void Acrescentar(StringBuilder destino, string trecho)
            => destino.Append(trecho.AsSpan(0, Math.Min(trecho.Length, LimiteDeCaracteres - destino.Length)));

        private static int? NumeroDaColuna(string? referencia)
        {
            if (string.IsNullOrEmpty(referencia))
                return null;

            var numero = 0;
            foreach (var letra in referencia.TakeWhile(char.IsAsciiLetterUpper))
                numero = Math.Min(numero * 26 + letra - 'A' + 1, LimiteDeColunas + 1);

            return numero == 0 ? null : numero;
        }

        private sealed class Pacote(ZipArchive zip)
        {
            private static readonly XmlReaderSettings Configuracao = new()
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreProcessingInstructions = true
            };

            private int _disponivel = LimiteDescompactado;

            public XmlReader? Abrir(string caminho)
                => zip.GetEntry(caminho) is { } entrada ? XmlReader.Create(Descompactar(entrada), Configuracao) : null;

            private MemoryStream Descompactar(ZipArchiveEntry entrada)
            {
                using var origem = entrada.Open();
                var destino = new MemoryStream();
                var bloco = new byte[81_920];

                for (int lidos; (lidos = origem.Read(bloco)) > 0;)
                {
                    _disponivel -= lidos;
                    if (_disponivel < 0)
                        throw new PlanilhaInvalidaException(
                            "O conteúdo da planilha é grande demais. Copie só os dados para o modelo e tente de novo.");

                    destino.Write(bloco, 0, lidos);
                }

                destino.Position = 0;
                return destino;
            }
        }
    }
}
