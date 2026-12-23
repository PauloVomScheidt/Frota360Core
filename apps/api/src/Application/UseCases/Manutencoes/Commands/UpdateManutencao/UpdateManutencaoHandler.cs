using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Veiculos;
using Frota360.Domain.Common;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Manutencoes.Commands.UpdateManutencao
{
    public sealed class UpdateManutencaoHandler(IManutencaoRepository repository,
                                                IVeiculoRepository veiculoRepository,
                                                ITipoManutencaoRepository tipoRepository,
                                                ICurrentUserService currentUser,
                                                IAuditoriaService auditoria,
                                                ILogger<UpdateManutencaoHandler> logger)
        : ICommandHandler<UpdateManutencaoCommand, ManutencaoResponse?>
    {
        public async Task<ManutencaoResponse?> HandleAsync(UpdateManutencaoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoAtualizacaoDaManutencaoId(logger, command.Id);

                var manutencao = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (manutencao is null)
                {
                    LogTentativaDeAtualizarManutencaoInexistente(logger, command.Id);
                    return null;
                }

                // Replanejar só faz sentido enquanto está pendente: o que já foi executado
                // vira histórico e não deve ser reescrito por este endpoint.
                if (manutencao.Status != StatusManutencao.Pendente)
                    throw new InvalidOperationException(
                        $"Manutenção {command.Id} está {manutencao.Status.ToString().ToLowerInvariant()} e não pode ser alterada.");

                var request = command.Data;

                var veiculo = await veiculoRepository.GetByIdAsync(request.VeiculoId, currentUser.EmpresaId)
                    ?? throw new InvalidOperationException($"Veículo {request.VeiculoId} não encontrado.");

                if (veiculo.Id != manutencao.VeiculoId)
                    RegrasDeVeiculo.ExigirAtivo(veiculo);

                var tipo = await tipoRepository.GetByIdAsync(request.TipoManutencaoId, currentUser.EmpresaId)
                    ?? throw new InvalidOperationException($"Tipo de manutenção {request.TipoManutencaoId} não encontrado.");

                VencimentoDaManutencao.Exigir(tipo, request.QuilometragemPrevista, request.DataPrevista);

                if (await repository.ExisteDuplicadaAsync(currentUser.EmpresaId, request.VeiculoId,
                        request.TipoManutencaoId, request.QuilometragemPrevista, ignorarId: manutencao.Id))
                    throw new InvalidOperationException(VencimentoDaManutencao.MensagemDeDuplicada(tipo, request.QuilometragemPrevista));

                // Veículo e tipo entram pelo nome legível, não pelo id: a auditoria é lida
                // por gente, e as navegações já vieram carregadas do repositório.
                var alteracoes = new AlteracoesBuilder()
                    .Comparar("Veículo", manutencao.Veiculo?.Placa ?? $"#{manutencao.VeiculoId}", veiculo.Placa)
                    .Comparar("Tipo", manutencao.Tipo?.Nome ?? $"#{manutencao.TipoManutencaoId}", tipo.Nome)
                    .Comparar("Quilometragem prevista", manutencao.QuilometragemPrevista, request.QuilometragemPrevista)
                    .Comparar("Data prevista", manutencao.DataPrevista, request.DataPrevista)
                    .Comparar("Observação", manutencao.Observacao, request.Observacao)
                    .Construir();

                manutencao.VeiculoId = veiculo.Id;
                manutencao.TipoManutencaoId = tipo.Id;
                manutencao.QuilometragemPrevista = request.QuilometragemPrevista;
                manutencao.DataPrevista = request.DataPrevista;
                manutencao.Observacao = request.Observacao;

                var atualizada = await repository.UpdateAsync(manutencao);
                atualizada.Veiculo = veiculo;
                atualizada.Tipo = tipo;

                LogManutencaoAtualizadaComSucesso(logger, atualizada.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Atualizou, atualizada.Id,
                    $"Replanejou a manutenção #{atualizada.Id} ({tipo.Nome}, veículo {veiculo.Placa})", alteracoes);

                return atualizada.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoAtualizarManutencaoId(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoAtualizacaoDaManutencaoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando atualização da manutenção Id {Id}");
        private static void LogIniciandoAtualizacaoDaManutencaoId(ILogger logger, int id) => _logIniciandoAtualizacaoDaManutencaoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeAtualizarManutencaoInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de atualizar manutenção inexistente. Id {Id}");
        private static void LogTentativaDeAtualizarManutencaoInexistente(ILogger logger, int id) => _logTentativaDeAtualizarManutencaoInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logManutencaoAtualizadaComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Manutenção atualizada com sucesso. Id {Id}");
        private static void LogManutencaoAtualizadaComSucesso(ILogger logger, int id) => _logManutencaoAtualizadaComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoAtualizarManutencaoId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao atualizar manutenção Id {Id}");
        private static void LogErroAoAtualizarManutencaoId(ILogger logger, Exception ex, int id) => _logErroAoAtualizarManutencaoId(logger, id, ex);
    }
}
