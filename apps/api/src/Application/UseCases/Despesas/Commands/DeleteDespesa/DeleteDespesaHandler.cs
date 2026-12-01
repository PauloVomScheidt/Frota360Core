using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Despesas.Commands.DeleteDespesa
{
    public sealed class DeleteDespesaHandler(IDespesaRepository repository,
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

        private static readonly Action<ILogger, int, Exception?> _logIniciandoRemocaoDaDespesaId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando remoção da despesa Id {Id}");
        private static void LogIniciandoRemocaoDaDespesaId(ILogger logger, int id) => _logIniciandoRemocaoDaDespesaId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeRemoverDespesaInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de remover despesa inexistente. Id {Id}");
        private static void LogTentativaDeRemoverDespesaInexistente(ILogger logger, int id) => _logTentativaDeRemoverDespesaInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logDespesaRemovidaComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Despesa removida com sucesso. Id {Id}");
        private static void LogDespesaRemovidaComSucesso(ILogger logger, int id) => _logDespesaRemovidaComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoRemoverDespesaId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao remover despesa Id {Id}");
        private static void LogErroAoRemoverDespesaId(ILogger logger, Exception ex, int id) => _logErroAoRemoverDespesaId(logger, id, ex);
    }
}
