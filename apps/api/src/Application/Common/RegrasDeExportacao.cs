using System.Globalization;

namespace Frota360.Application.Common
{
    public static class RegrasDeExportacao
    {
        /// <summary>
        /// A exportação ignora a paginação da tela, então precisa de um teto próprio: a API roda
        /// com memória limitada, e o histórico inteiro de uma frota grande não cabe de uma vez.
        /// </summary>
        public const int LimiteDeLinhas = 10_000;

        public static void ExigirDentroDoLimite(int total)
        {
            if (total > LimiteDeLinhas)
                throw new InvalidOperationException(string.Create(CultureInfo.GetCultureInfo("pt-BR"),
                    $"São {total:N0} linhas, e a exportação aceita até {LimiteDeLinhas:N0}. Escolha um período menor."));
        }

        public static string NomeDoArquivo(string assunto) => $"{assunto}-{DateTime.Now:yyyy-MM-dd}.xlsx";
    }
}
