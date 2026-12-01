using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Abastecimentos.Commands.DeleteAbastecimento
{
    public sealed class DeleteAbastecimentoHandler(IAbastecimentoRepository repository,
                                                   ICurrentUserService currentUser,
                                                   IAuditoriaService auditoria,
                                                   ILogger<DeleteAbastecimentoHandler> logger)
        : ICommandHandler<DeleteAbastecimentoCommand, bool>
    {
        public async Task<bool> HandleAsync(DeleteAbastecimentoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoRemocaoDoAbastecimentoId(logger, command.Id);

                var abastecimento = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (abastecimento is null)
                {
                    LogTentativaDeRemoverAbastecimentoInexistente(logger, command.Id);
                    return false;
                }

                await repository.DeleteAsync(abastecimento);

                LogAbastecimentoRemovidoComSucesso(logger, command.Id);

                // A quilometragem que este lançamento tenha feito o veículo avançar fica onde
                // está: o odômetro nunca anda para trás, e o carro rodou de verdade.

                // A descrição carrega os números porque o registro deixou de existir: é o
                // único lugar onde o gasto excluído continua legível.
                await auditoria.RegistrarAsync(EntidadesAuditadas.Abastecimento, AcoesAuditoria.Excluiu, command.Id,
                    $"Excluiu o abastecimento #{command.Id} de R$ {abastecimento.Valor:0.00} " +
                    $"no veículo {abastecimento.Veiculo?.Placa} de {abastecimento.Motorista?.Nome}");

                return true;
            }
            catch (Exception ex)
            {
                LogErroAoRemoverAbastecimentoId(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoRemocaoDoAbastecimentoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando remoção do abastecimento Id {Id}");
        private static void LogIniciandoRemocaoDoAbastecimentoId(ILogger logger, int id) => _logIniciandoRemocaoDoAbastecimentoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeRemoverAbastecimentoInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de remover abastecimento inexistente. Id {Id}");
        private static void LogTentativaDeRemoverAbastecimentoInexistente(ILogger logger, int id) => _logTentativaDeRemoverAbastecimentoInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logAbastecimentoRemovidoComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Abastecimento removido com sucesso. Id {Id}");
        private static void LogAbastecimentoRemovidoComSucesso(ILogger logger, int id) => _logAbastecimentoRemovidoComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoRemoverAbastecimentoId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao remover abastecimento Id {Id}");
        private static void LogErroAoRemoverAbastecimentoId(ILogger logger, Exception ex, int id) => _logErroAoRemoverAbastecimentoId(logger, id, ex);
    }
}
