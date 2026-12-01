using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Manutencoes.Commands.DeleteManutencao
{
    public sealed partial class DeleteManutencaoHandler(IManutencaoRepository repository,
                                                ICurrentUserService currentUser,
                                                IAuditoriaService auditoria,
                                                ILogger<DeleteManutencaoHandler> logger)
        : ICommandHandler<DeleteManutencaoCommand, bool>
    {
        public async Task<bool> HandleAsync(DeleteManutencaoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoRemocaoDaManutencaoId(logger, command.Id);

                var manutencao = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (manutencao is null)
                {
                    LogTentativaDeRemoverManutencaoInexistente(logger, command.Id);
                    return false;
                }

                await repository.DeleteAsync(manutencao);

                LogManutencaoRemovidaComSucesso(logger, command.Id);

                // Enquanto não existe "cancelar", o DELETE é o caminho de descarte —
                // então esta linha costuma ser a única memória do agendamento.
                await auditoria.RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Excluiu, command.Id,
                    $"Descartou a manutenção #{command.Id} ({manutencao.Tipo?.Nome}, veículo {manutencao.Veiculo?.Placa})");

                return true;
            }
            catch (Exception ex)
            {
                LogErroAoRemoverManutencaoId(logger, ex, command.Id);
                throw;
            }
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Iniciando remoção da manutenção Id {Id}")]
        private static partial void LogIniciandoRemocaoDaManutencaoId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Tentativa de remover manutenção inexistente. Id {Id}")]
        private static partial void LogTentativaDeRemoverManutencaoInexistente(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Information, Message = "Manutenção removida com sucesso. Id {Id}")]
        private static partial void LogManutencaoRemovidaComSucesso(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Error, Message = "Erro ao remover manutenção Id {Id}")]
        private static partial void LogErroAoRemoverManutencaoId(ILogger logger, Exception ex, int id);
    }
}
