using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Rotas.Commands.DeleteRota
{
    public sealed partial class DeleteRotaHandler(IRotaRepository repository,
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

        [LoggerMessage(Level = LogLevel.Information, Message = "Iniciando remoção da rota Id {Id}")]
        private static partial void LogIniciandoRemocaoDaRotaId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Tentativa de remover rota inexistente. Id {Id}")]
        private static partial void LogTentativaDeRemoverRotaInexistente(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Information, Message = "Rota removida com sucesso. Id {Id}")]
        private static partial void LogRotaRemovidaComSucesso(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Error, Message = "Erro ao remover rota Id {Id}")]
        private static partial void LogErroAoRemoverRotaId(ILogger logger, Exception ex, int id);
    }
}
