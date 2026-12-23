using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Documento.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Documentos.Queries.GetResumoDocumentos
{
    public sealed class GetResumoDocumentosHandler(IDocumentoRepository repository,
                                      ICurrentUserService currentUser,
                                      ILogger<GetResumoDocumentosHandler> logger)
        : IQueryHandler<GetResumoDocumentosQuery, ResumoDocumentosResponse>
    {
        public async Task<ResumoDocumentosResponse> HandleAsync(GetResumoDocumentosQuery query, CancellationToken cancellationToken = default)
        {
            try
            {
                LogConsultando(logger);
                return (await repository.ListarAsync(currentUser.EmpresaId)).Resumir();
            }
            catch (Exception ex)
            {
                LogErro(logger, ex);
                throw;
            }
        }

        private static readonly Action<ILogger, Exception?> _logConsultando =
            LoggerMessage.Define(LogLevel.Information, default, "Consultando resumo dos documentos");
        private static void LogConsultando(ILogger logger) => _logConsultando(logger, null);

        private static readonly Action<ILogger, Exception?> _logErro =
            LoggerMessage.Define(LogLevel.Error, default, "Erro ao consultar resumo dos documentos");
        private static void LogErro(ILogger logger, Exception ex) => _logErro(logger, ex);
    }
}
