using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Documentos.Commands.DeleteDocumento
{
    public sealed class DeleteDocumentoHandler(IDocumentoRepository repository,
                                               ICurrentUserService currentUser,
                                               IAuditoriaService auditoria,
                                               ILogger<DeleteDocumentoHandler> logger)
        : ICommandHandler<DeleteDocumentoCommand, bool>
    {
        public async Task<bool> HandleAsync(DeleteDocumentoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciando(logger, command.Id);

                var documento = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (documento is null)
                {
                    LogInexistente(logger, command.Id);
                    return false;
                }

                await repository.DeleteAsync(documento);

                LogRemovido(logger, command.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.Documento, AcoesAuditoria.Excluiu, command.Id,
                    $"Excluiu o documento {documento.Identificar()}, com vencimento em {documento.DataVencimento:dd/MM/yyyy}");

                return true;
            }
            catch (Exception ex)
            {
                LogErro(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciando =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando remoção do documento Id {Id}");
        private static void LogIniciando(ILogger logger, int id) => _logIniciando(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de remover documento inexistente. Id {Id}");
        private static void LogInexistente(ILogger logger, int id) => _logInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logRemovido =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Documento removido com sucesso. Id {Id}");
        private static void LogRemovido(ILogger logger, int id) => _logRemovido(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErro =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao remover documento Id {Id}");
        private static void LogErro(ILogger logger, Exception ex, int id) => _logErro(logger, id, ex);
    }
}
