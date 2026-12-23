using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Documento.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Documentos.Queries.GetAllDocumentos
{
    public sealed class GetAllDocumentosHandler(IDocumentoRepository repository,
                                      ICurrentUserService currentUser,
                                      ILogger<GetAllDocumentosHandler> logger)
        : IQueryHandler<GetAllDocumentosQuery, IEnumerable<DocumentoResponse>>
    {
        public async Task<IEnumerable<DocumentoResponse>> HandleAsync(GetAllDocumentosQuery query, CancellationToken cancellationToken = default)
        {
            try
            {
                LogConsultando(logger);
                return (await repository.ListarAsync(currentUser.EmpresaId)).Select(d => d.ToResponse()).ToList();
            }
            catch (Exception ex)
            {
                LogErro(logger, ex);
                throw;
            }
        }

        private static readonly Action<ILogger, Exception?> _logConsultando =
            LoggerMessage.Define(LogLevel.Information, default, "Consultando documentos");
        private static void LogConsultando(ILogger logger) => _logConsultando(logger, null);

        private static readonly Action<ILogger, Exception?> _logErro =
            LoggerMessage.Define(LogLevel.Error, default, "Erro ao consultar documentos");
        private static void LogErro(ILogger logger, Exception ex) => _logErro(logger, ex);
    }
}
