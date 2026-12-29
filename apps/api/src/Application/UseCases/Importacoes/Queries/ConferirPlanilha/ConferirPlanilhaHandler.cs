using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Importacao.Response;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Importacoes.Queries.ConferirPlanilha
{
    public sealed class ConferirPlanilhaHandler(AnalisadorDaImportacao analisador, ILogger<ConferirPlanilhaHandler> logger)
        : IQueryHandler<ConferirPlanilhaQuery, ImportacaoConferidaResponse>
    {
        public async Task<ImportacaoConferidaResponse> HandleAsync(ConferirPlanilhaQuery query, CancellationToken cancellationToken = default)
        {
            var analise = await analisador.AnalisarAsync(query.Data.Arquivo);
            LogConferida(logger, query.Data.Arquivo.Length, analise.ComErro, null);
            return analise.ToResponse();
        }

        private static readonly Action<ILogger, int, int, Exception?> LogConferida =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Planilha de {Bytes} bytes conferida. Linhas com erro: {ComErro}");
    }
}
