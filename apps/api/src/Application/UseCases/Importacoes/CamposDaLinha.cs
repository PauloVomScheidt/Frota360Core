using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Frota360.Domain.Common;

namespace Frota360.Application.UseCases.Importacoes
{
    /// <summary>Lê os campos de uma linha pelo título da coluna, acumulando os erros em vez de parar no primeiro.</summary>
    public sealed partial class CamposDaLinha(LinhaLida linha, IReadOnlyDictionary<string, int> colunas, bool datasDesde1904)
    {
        private const int DiasEntre1900E1904 = 1_462;
        private static readonly CultureInfo Brasil = CultureInfo.GetCultureInfo("pt-BR");
        private static readonly string[] FormatosDeData = ["d/M/yyyy", "yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss"];

        public int Numero => linha.Numero;
        public List<string> Erros { get; } = [];

        public string? Texto(string titulo) => Celula(titulo)?.Texto;

        public int? Inteiro(string titulo)
        {
            if (Celula(titulo) is not { } celula)
                return null;

            // "52.000" digitado como texto é milhar; numa célula numérica o ponto é decimal.
            var numero = celula.Numerica ? Invariante(celula.Texto) : MilharInteiro().IsMatch(celula.Texto) ? DoBrasil(celula.Texto) : null;

            if (numero is decimal n && n == decimal.Truncate(n) && n is >= 0 and <= int.MaxValue)
                return (int)n;

            Erros.Add($"{titulo}: \"{Resumir(celula.Texto)}\" não é um número inteiro.");
            return null;
        }

        public decimal? Decimal(string titulo)
        {
            if (Celula(titulo) is not { } celula)
                return null;

            var numero = celula.Numerica ? Invariante(celula.Texto) : DoBrasil(celula.Texto.Replace("R$", string.Empty).Trim());

            if (numero is null)
                Erros.Add($"{titulo}: \"{Resumir(celula.Texto)}\" não é um valor.");

            return numero;
        }

        public DateTime? Data(string titulo)
        {
            if (Celula(titulo) is not { } celula)
                return null;

            if (celula.Numerica && Invariante(celula.Texto) is decimal serial)
            {
                var dias = decimal.Truncate(serial) + (datasDesde1904 ? DiasEntre1900E1904 : 0);
                if (dias is > 0 and < 2_958_466)
                    return DateTime.FromOADate((double)dias);
            }
            else if (DateTime.TryParseExact(celula.Texto, FormatosDeData, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
            {
                return data.Date;
            }

            Erros.Add($"{titulo}: \"{Resumir(celula.Texto)}\" não é uma data. Use dia/mês/ano.");
            return null;
        }

        public void ExigirPreenchidos(IEnumerable<ColunaDaImportacao> obrigatorias)
        {
            foreach (var coluna in obrigatorias.Where(c => c.Obrigatoria && !linha.Celulas.ContainsKey(colunas[c.Titulo])))
                Erros.Add($"Preencha a coluna {coluna.Titulo}.");
        }

        /// <summary>Títulos e nomes comparados sem acento, caixa ou espaço sobrando.</summary>
        public static string Chave(string texto)
        {
            var semAcento = texto.Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);

            return Espacos().Replace(string.Concat(semAcento), " ").Trim().ToUpperInvariant();
        }

        private CelulaLida? Celula(string titulo)
        {
            if (!colunas.TryGetValue(titulo, out var coluna) || !linha.Celulas.TryGetValue(coluna, out var celula))
                return null;

            if (!celula.Formula)
                return celula;

            Erros.Add($"{titulo}: a célula tem uma fórmula. Cole só o valor.");
            return null;
        }

        private static decimal? Invariante(string texto)
            => decimal.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out var numero) ? numero : null;

        private static decimal? DoBrasil(string texto)
            => decimal.TryParse(texto, NumberStyles.Number, Brasil, out var numero) ? numero : null;

        private static string Resumir(string texto) => texto.Length <= 40 ? texto : $"{texto[..40]}…";

        [GeneratedRegex(@"^(\d+|\d{1,3}(\.\d{3})+)$", RegexOptions.None, matchTimeoutMilliseconds: 1_000)]
        private static partial Regex MilharInteiro();

        [GeneratedRegex(@"\s+", RegexOptions.None, matchTimeoutMilliseconds: 1_000)]
        private static partial Regex Espacos();
    }
}
