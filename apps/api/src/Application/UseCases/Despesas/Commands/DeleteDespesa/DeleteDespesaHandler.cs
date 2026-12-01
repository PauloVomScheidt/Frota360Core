using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Despesas.Commands.DeleteDespesa
{
    public sealed partial class DeleteDespesaHandler(IDespesaRepository repository,
                                             ICurrentUserService currentUser,
                                             IAuditoriaService auditoria,
                                             ILogger<DeleteDespesaHandler> logger)
        : ICommandHandler<DeleteDespesaCommand, bool>
    {
        public async Task<bool> HandleAsync(DeleteDespesaCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoRemocaoDaDespesaId(logger, command.Id);

                var despesa = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (despesa is null)
                {
                    LogTentativaDeRemoverDespesaInexistente(logger, command.Id);
                    return false;
                }

                await repository.DeleteAsync(despesa);

                LogDespesaRemovidaComSucesso(logger, command.Id);

                // A descrição carrega os números porque o registro deixou de existir: é o
                // único lugar onde o gasto excluído continua legível.
                await auditoria.RegistrarAsync(EntidadesAuditadas.Despesa, AcoesAuditoria.Excluiu, command.Id,
                    $"Excluiu a despesa #{command.Id} de R$ {despesa.Valor:0.00} " +
                    $"({despesa.Tipo?.Nome}) no veículo {despesa.Veiculo?.Placa}");

                return true;
            }
            catch (Exception ex)
            {
                LogErroAoRemoverDespesaId(logger, ex, command.Id);
                throw;
            }
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Iniciando remoção da despesa Id {Id}")]
        private static partial void LogIniciandoRemocaoDaDespesaId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Tentativa de remover despesa inexistente. Id {Id}")]
        private static partial void LogTentativaDeRemoverDespesaInexistente(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Information, Message = "Despesa removida com sucesso. Id {Id}")]
        private static partial void LogDespesaRemovidaComSucesso(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Error, Message = "Erro ao remover despesa Id {Id}")]
        private static partial void LogErroAoRemoverDespesaId(ILogger logger, Exception ex, int id);
    }
}
