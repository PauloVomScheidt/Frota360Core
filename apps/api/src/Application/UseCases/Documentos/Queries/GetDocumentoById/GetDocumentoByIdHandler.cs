using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Documento.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Documentos.Queries.GetDocumentoById
{
    public sealed class GetDocumentoByIdHandler(IDocumentoRepository repository,
                                      ICurrentUserService currentUser,
                                      ILogger<GetDocumentoByIdHandler> logger)
        : IQueryHandler<GetDocumentoByIdQuery, DocumentoResponse?>
    {
        public async Task<DocumentoResponse?> HandleAsync(GetDocumentoByIdQuery query, CancellationToken cancellationToken = default)
        {
            try
            {
                LogConsultando(logger, query.Id);
                return (await repository.GetByIdAsync(query.Id, currentUser.EmpresaId))?.ToResponse();
            }
            catch (Exception ex)
            {
                LogErro(logger, ex, query.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logConsultando =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Consultando documento Id {Id}");
        private static void LogConsultando(ILogger logger, int id) => _logConsultando(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErro =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao consultar documento Id {Id}");
        private static void LogErro(ILogger logger, Exception ex, int id) => _logErro(logger, id, ex);
    }
}
