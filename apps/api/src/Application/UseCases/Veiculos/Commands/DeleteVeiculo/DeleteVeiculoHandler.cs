using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Veiculos.Commands.DeleteVeiculo
{
    public sealed class DeleteVeiculoHandler(IVeiculoRepository repository,
                                             IRotaRepository rotaRepository,
                                             IAbastecimentoRepository abastecimentoRepository,
                                             IDespesaRepository despesaRepository,
                                             IManutencaoRepository manutencaoRepository,
                                             IDocumentoRepository documentoRepository,
                                             ICurrentUserService currentUser,
                                             IAuditoriaService auditoria,
                                             ILogger<DeleteVeiculoHandler> logger)
        : ICommandHandler<DeleteVeiculoCommand, bool>
    {
        public async Task<bool> HandleAsync(DeleteVeiculoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoRemocaoDoVeiculoId(logger, command.Id);

                var veiculo = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (veiculo is null)
                {
                    LogTentativaDeRemoverVeiculoInexistente(logger, command.Id);
                    return false;
                }

                // RN08 — veículo com rota associada não some: a rota guarda o histórico de
                // quilometragem da frota e ficaria apontando para um registro inexistente.
                if (await rotaRepository.ExisteComVeiculoAsync(currentUser.EmpresaId, veiculo.Id))
                    throw new InvalidOperationException(
                        "Não é possível excluir um veículo com rotas associadas. Inative-o para tirá-lo das listas sem perder o histórico.");

                // Mesma regra para abastecimento: a FK é Restrict, então sem esta guarda o
                // banco recusaria a exclusão e o usuário veria um 500 em vez da explicação.
                if (await abastecimentoRepository.ExisteComVeiculoAsync(currentUser.EmpresaId, veiculo.Id))
                    throw new InvalidOperationException(
                        "Não é possível excluir um veículo com abastecimentos lançados. Inative-o para tirá-lo das listas sem perder o histórico.");

                // Terceira guarda, mesma razão: a FK da despesa também é Restrict.
                if (await despesaRepository.ExisteComVeiculoAsync(currentUser.EmpresaId, veiculo.Id))
                    throw new InvalidOperationException(
                        "Não é possível excluir um veículo com despesas lançadas. Inative-o para tirá-lo das listas sem perder o histórico.");

                if (await manutencaoRepository.ExisteComVeiculoAsync(currentUser.EmpresaId, veiculo.Id))
                    throw new InvalidOperationException(
                        "Não é possível excluir um veículo com manutenções registradas. Inative-o para tirá-lo das listas sem perder o histórico.");

                if (await documentoRepository.ExisteComVeiculoAsync(currentUser.EmpresaId, veiculo.Id))
                    throw new InvalidOperationException(
                        "Não é possível excluir um veículo com documentos cadastrados. Exclua os documentos antes ou inative o veículo.");

                await repository.DeleteAsync(veiculo);

                LogVeiculoRemovidoComSucesso(logger, command.Id);

                // A descrição carrega placa e modelo porque o registro deixou de existir:
                // depois disso o id sozinho não identifica mais nada.
                await auditoria.RegistrarAsync(EntidadesAuditadas.Veiculo, AcoesAuditoria.Excluiu, command.Id,
                    $"Excluiu o veículo {veiculo.Placa} ({veiculo.MarcaVeiculo} {veiculo.NomeVeiculo})");

                return true;
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoRemoverVeiculoId(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoRemocaoDoVeiculoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando remoção do veículo Id {Id}");
        private static void LogIniciandoRemocaoDoVeiculoId(ILogger logger, int id) => _logIniciandoRemocaoDoVeiculoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeRemoverVeiculoInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de remover veículo inexistente. Id {Id}");
        private static void LogTentativaDeRemoverVeiculoInexistente(ILogger logger, int id) => _logTentativaDeRemoverVeiculoInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logVeiculoRemovidoComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Veículo removido com sucesso. Id {Id}");
        private static void LogVeiculoRemovidoComSucesso(ILogger logger, int id) => _logVeiculoRemovidoComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoRemoverVeiculoId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao remover veículo Id {Id}");
        private static void LogErroAoRemoverVeiculoId(ILogger logger, Exception ex, int id) => _logErroAoRemoverVeiculoId(logger, id, ex);
    }
}
