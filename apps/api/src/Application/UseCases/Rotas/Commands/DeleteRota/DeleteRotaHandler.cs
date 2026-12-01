using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Rotas.Commands.DeleteRota
{
    public sealed class DeleteRotaHandler(IRotaRepository repository,
                                          ICurrentUserService currentUser,
                                          IAuditoriaService auditoria,
                                          ILogger<DeleteRotaHandler> logger)
        : ICommandHandler<DeleteRotaCommand, bool>
    {
        public async Task<bool> HandleAsync(DeleteRotaCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoRemocaoDaRotaId(logger, command.Id);

                var rota = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (rota is null)
                {
                    LogTentativaDeRemoverRotaInexistente(logger, command.Id);
                    return false;
                }

                await repository.DeleteAsync(rota);

                LogRotaRemovidaComSucesso(logger, command.Id);

                // Excluir rota é hoje o único jeito de desfazer um encerramento errado
                // (a API não expõe o caminho inverso) — vale registrar com o percurso inteiro.
                await auditoria.RegistrarAsync(EntidadesAuditadas.Rota, AcoesAuditoria.Excluiu, command.Id,
                    $"Excluiu a rota #{command.Id} ({rota.EnderecoPartida} → {rota.EnderecoChegada}) de {rota.Motorista?.Nome ?? "motorista removido"}");

                return true;
            }
            catch (Exception ex)
            {
                LogErroAoRemoverRotaId(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoRemocaoDaRotaId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando remoção da rota Id {Id}");
        private static void LogIniciandoRemocaoDaRotaId(ILogger logger, int id) => _logIniciandoRemocaoDaRotaId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeRemoverRotaInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de remover rota inexistente. Id {Id}");
        private static void LogTentativaDeRemoverRotaInexistente(ILogger logger, int id) => _logTentativaDeRemoverRotaInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logRotaRemovidaComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Rota removida com sucesso. Id {Id}");
        private static void LogRotaRemovidaComSucesso(ILogger logger, int id) => _logRotaRemovidaComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoRemoverRotaId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao remover rota Id {Id}");
        private static void LogErroAoRemoverRotaId(ILogger logger, Exception ex, int id) => _logErroAoRemoverRotaId(logger, id, ex);
    }
}
