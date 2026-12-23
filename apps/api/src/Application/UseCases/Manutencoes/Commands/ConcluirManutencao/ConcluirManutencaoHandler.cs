using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Manutencao.Request;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Veiculos;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Manutencoes.Commands.ConcluirManutencao
{
    /// <summary>
    /// Fecha o ciclo da manutenção: registra o que foi executado de fato e, de quebra,
    /// aproveita a quilometragem informada para manter o veículo atualizado — é o momento
    /// em que alguém olhou o odômetro de verdade.
    /// </summary>
    public sealed class ConcluirManutencaoHandler(IManutencaoRepository repository,
                                                  IVeiculoRepository veiculoRepository,
                                                  ICurrentUserService currentUser,
                                                  IAuditoriaService auditoria,
                                                  ILogger<ConcluirManutencaoHandler> logger)
        : ICommandHandler<ConcluirManutencaoCommand, ManutencaoResponse?>
    {
        public async Task<ManutencaoResponse?> HandleAsync(ConcluirManutencaoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoConclusaoDaManutencaoId(logger, command.Id);

                var manutencao = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (manutencao is null)
                {
                    LogTentativaDeConcluirManutencaoInexistente(logger, command.Id);
                    return null;
                }

                if (manutencao.Status != StatusManutencao.Pendente)
                    throw new InvalidOperationException(
                        $"Manutenção {command.Id} já está {manutencao.Status.ToString().ToLowerInvariant()}.");

                var request = command.Data;
                var proxima = request.Proxima is null ? null : await MontarProximaAsync(manutencao, request.Proxima);

                manutencao.Status = StatusManutencao.Realizada;
                manutencao.QuilometragemRealizada = request.QuilometragemRealizada;
                manutencao.DataRealizacao = request.DataRealizacao;
                manutencao.Custo = request.Custo;

                if (!string.IsNullOrWhiteSpace(request.Observacao))
                    manutencao.Observacao = request.Observacao;

                var concluida = proxima is null
                    ? await repository.UpdateAsync(manutencao)
                    : await repository.ConcluirEAgendarAsync(manutencao, proxima);

                var (placa, odometroAnterior) =
                    await OdometroPelaManutencao.AvancarAsync(
                        veiculoRepository, currentUser.EmpresaId, concluida.VeiculoId, request.QuilometragemRealizada);

                if (odometroAnterior is int anterior)
                    LogQuilometragemDoVeiculoAtualizadaDeParaPela(logger, concluida.VeiculoId, anterior, request.QuilometragemRealizada);

                LogManutencaoConcluidaComSucesso(logger, concluida.Id, concluida.QuilometragemRealizada);

                var alteracoes = new AlteracoesBuilder()
                    .Comparar("Status", StatusManutencao.Pendente.ToString(), StatusManutencao.Realizada.ToString())
                    .Comparar("Quilometragem realizada", null, concluida.QuilometragemRealizada)
                    .Comparar("Custo", null, concluida.Custo)
                    .Comparar($"Odômetro do veículo {placa}", odometroAnterior, odometroAnterior is null ? null : request.QuilometragemRealizada)
                    .Construir();

                await auditoria.RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Concluiu, concluida.Id,
                    $"Concluiu a manutenção #{concluida.Id} ({concluida.Tipo?.Nome}, veículo {placa}) aos {concluida.QuilometragemRealizada} km",
                    alteracoes);

                if (proxima is not null)
                    await auditoria.RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Criou, proxima.Id,
                        $"Agendou {concluida.Tipo?.Nome} para o veículo {placa} {VencimentoDaManutencao.Descrever(proxima)}, ao concluir a manutenção #{concluida.Id}");

                return concluida.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoConcluirManutencaoId(logger, ex, command.Id);
                throw;
            }
        }

        /// <summary>As recusas vêm antes de a conclusão ser gravada, para o usuário corrigir ou desistir da próxima.</summary>
        private async Task<Manutencao> MontarProximaAsync(Manutencao atual, ProximaManutencaoRequest request)
        {
            if (atual.Veiculo is not null)
                RegrasDeVeiculo.ExigirAtivo(atual.Veiculo);

            if (atual.Tipo is { Ativo: false })
                throw new InvalidOperationException(
                    $"O tipo de manutenção \"{atual.Tipo.Nome}\" está inativo. Conclua sem agendar a próxima.");

            VencimentoDaManutencao.Exigir(atual.Tipo, request.QuilometragemPrevista, request.DataPrevista);

            if (await repository.ExisteDuplicadaAsync(currentUser.EmpresaId, atual.VeiculoId,
                    atual.TipoManutencaoId, request.QuilometragemPrevista, ignorarId: atual.Id))
                throw new InvalidOperationException(VencimentoDaManutencao.MensagemDeDuplicada(atual.Tipo, request.QuilometragemPrevista));

            return new Manutencao
            {
                EmpresaId = currentUser.EmpresaId,
                VeiculoId = atual.VeiculoId,
                TipoManutencaoId = atual.TipoManutencaoId,
                QuilometragemPrevista = request.QuilometragemPrevista,
                DataPrevista = request.DataPrevista,
                Status = StatusManutencao.Pendente,
                DataInclusao = DateTime.Now
            };
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoConclusaoDaManutencaoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando conclusão da manutenção Id {Id}");
        private static void LogIniciandoConclusaoDaManutencaoId(ILogger logger, int id) => _logIniciandoConclusaoDaManutencaoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeConcluirManutencaoInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de concluir manutenção inexistente. Id {Id}");
        private static void LogTentativaDeConcluirManutencaoInexistente(ILogger logger, int id) => _logTentativaDeConcluirManutencaoInexistente(logger, id, null);

        private static readonly Action<ILogger, int, int?, Exception?> _logManutencaoConcluidaComSucesso =
            LoggerMessage.Define<int, int?>(LogLevel.Information, default, "Manutenção concluída com sucesso. Id {Id} | Realizada em {Km} km");
        private static void LogManutencaoConcluidaComSucesso(ILogger logger, int id, int? km) => _logManutencaoConcluidaComSucesso(logger, id, km, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoConcluirManutencaoId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao concluir manutenção Id {Id}");
        private static void LogErroAoConcluirManutencaoId(ILogger logger, Exception ex, int id) => _logErroAoConcluirManutencaoId(logger, id, ex);

        private static readonly Action<ILogger, int, int, int, Exception?> _logQuilometragemDoVeiculoAtualizadaDeParaPela =
            LoggerMessage.Define<int, int, int>(LogLevel.Information, default, "Quilometragem do veículo {VeiculoId} atualizada de {Anterior} para {Atual} pela conclusão da manutenção");
        private static void LogQuilometragemDoVeiculoAtualizadaDeParaPela(ILogger logger, int veiculoId, int anterior, int atual) => _logQuilometragemDoVeiculoAtualizadaDeParaPela(logger, veiculoId, anterior, atual, null);
    }
}
