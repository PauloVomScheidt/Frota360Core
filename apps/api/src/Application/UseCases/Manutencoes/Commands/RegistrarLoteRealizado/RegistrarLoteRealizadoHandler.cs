using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Manutencao.Request;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Manutencoes.Commands.RegistrarLoteRealizado
{
    /// <summary>
    /// Registra a mesma manutenção, já feita, em vários veículos. Cada item conclui a pendente indicada
    /// ou nasce realizado, e tudo vai num único SaveChanges: ou o lote inteiro entra, ou nada.
    /// </summary>
    public sealed class RegistrarLoteRealizadoHandler(IManutencaoRepository repository,
                                                      IVeiculoRepository veiculoRepository,
                                                      ITipoManutencaoRepository tipoRepository,
                                                      ICurrentUserService currentUser,
                                                      IAuditoriaService auditoria,
                                                      ILogger<RegistrarLoteRealizadoHandler> logger)
        : ICommandHandler<RegistrarLoteRealizadoCommand, LoteDeManutencoesResponse>
    {
        private sealed record Lancamento(Veiculo Veiculo, Manutencao Realizada, bool Concluiu, Manutencao? Proxima, int? OdometroAnterior);

        public async Task<LoteDeManutencoesResponse> HandleAsync(RegistrarLoteRealizadoCommand command, CancellationToken cancellationToken = default)
        {
            var request = command.Data;

            try
            {
                LogIniciandoLote(logger, request.TipoManutencaoId, request.Itens.Count);

                var tipo = await RegrasDeLote.ExigirTipoAsync(tipoRepository, request.TipoManutencaoId, currentUser.EmpresaId);
                var veiculos = await RegrasDeLote.ExigirVeiculosAsync(
                    veiculoRepository, [.. request.Itens.Select(i => i.VeiculoId)], currentUser.EmpresaId);

                var idsParaConcluir = request.Itens.Where(i => i.ManutencaoId is not null).Select(i => i.ManutencaoId!.Value).ToList();
                var paraConcluir = (await repository.ListarPorIdsAsync(currentUser.EmpresaId, idsParaConcluir)).ToDictionary(m => m.Id);
                var outrasPendentes = (await repository.ListarPendentesAsync(currentUser.EmpresaId))
                    .Where(p => !paraConcluir.ContainsKey(p.Id))
                    .ToList();

                foreach (var item in request.Itens)
                    ExigirItem(item, tipo, veiculos[item.VeiculoId], request.DataRealizacao, paraConcluir, outrasPendentes);

                var custos = RegrasDeLote.DividirNota(request.ValorTotal, request.Itens.Count);
                var lancamentos = request.Itens
                    .Select((item, i) => Lancar(item, request, tipo, veiculos[item.VeiculoId], paraConcluir, custos[i]))
                    .ToList();

                await repository.GravarLoteAsync(
                [
                    .. lancamentos.Where(l => !l.Concluiu).Select(l => l.Realizada),
                    .. lancamentos.Where(l => l.Proxima is not null).Select(l => l.Proxima!)
                ]);
                LogLoteRegistrado(logger, tipo.Id, lancamentos.Count);

                foreach (var lancamento in lancamentos)
                    await AuditarAsync(lancamento, tipo);

                return new LoteDeManutencoesResponse
                {
                    Quantidade = lancamentos.Count,
                    ProximasAgendadas = lancamentos.Count(l => l.Proxima is not null)
                };
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroNoLote(logger, ex, request.TipoManutencaoId);
                throw;
            }
        }

        private static void ExigirItem(RealizadaDoLoteRequest item, TipoManutencao tipo, Veiculo veiculo, DateTime dataRealizacao,
                                       Dictionary<int, Manutencao> paraConcluir, List<Manutencao> outrasPendentes)
        {
            if (item.ManutencaoId is int id
                && (!paraConcluir.TryGetValue(id, out var pendente)
                    || pendente.VeiculoId != veiculo.Id
                    || pendente.TipoManutencaoId != tipo.Id
                    || pendente.Status != StatusManutencao.Pendente))
                throw new InvalidOperationException(
                    $"{veiculo.Placa}: a manutenção agendada não está mais pendente. Feche a janela e abra o lote de novo.");

            if (item.Proxima is null)
                return;

            if (item.Proxima.QuilometragemPrevista <= item.QuilometragemRealizada)
                throw new InvalidOperationException($"{veiculo.Placa}: a quilometragem da próxima manutenção deve ser maior que a realizada.");

            if (item.Proxima.DataPrevista <= dataRealizacao)
                throw new InvalidOperationException($"{veiculo.Placa}: o prazo da próxima manutenção deve ser posterior à data de realização.");

            RegrasDeLote.ExigirAgendavel(
                veiculo, tipo, item.Proxima.QuilometragemPrevista, item.Proxima.DataPrevista, outrasPendentes);
        }

        private Lancamento Lancar(RealizadaDoLoteRequest item, RegistrarLoteRealizadoRequest request, TipoManutencao tipo,
                                  Veiculo veiculo, Dictionary<int, Manutencao> paraConcluir, decimal? custo)
        {
            var realizada = item.ManutencaoId is int id ? paraConcluir[id] : Nova(veiculo, tipo);

            realizada.Status = StatusManutencao.Realizada;
            realizada.QuilometragemRealizada = item.QuilometragemRealizada;
            realizada.DataRealizacao = request.DataRealizacao;
            realizada.Custo = custo;

            if (!string.IsNullOrWhiteSpace(request.Observacao))
                realizada.Observacao = request.Observacao;

            Manutencao? proxima = null;
            if (item.Proxima is not null)
            {
                proxima = Nova(veiculo, tipo);
                proxima.QuilometragemPrevista = item.Proxima.QuilometragemPrevista;
                proxima.DataPrevista = item.Proxima.DataPrevista;
            }

            int? odometroAnterior = null;
            if (item.QuilometragemRealizada > veiculo.Quilometragem)
            {
                odometroAnterior = veiculo.Quilometragem;
                veiculo.Quilometragem = item.QuilometragemRealizada;
            }

            return new Lancamento(veiculo, realizada, item.ManutencaoId is not null, proxima, odometroAnterior);
        }

        private Manutencao Nova(Veiculo veiculo, TipoManutencao tipo) => new()
        {
            EmpresaId = currentUser.EmpresaId,
            VeiculoId = veiculo.Id,
            TipoManutencaoId = tipo.Id,
            Status = StatusManutencao.Pendente,
            DataInclusao = DateTime.Now
        };

        private async Task AuditarAsync(Lancamento lancamento, TipoManutencao tipo)
        {
            var (veiculo, realizada, concluiu, proxima, odometroAnterior) = lancamento;

            var alteracoes = new AlteracoesBuilder()
                .Comparar("Status", concluiu ? StatusManutencao.Pendente.ToString() : null, StatusManutencao.Realizada.ToString())
                .Comparar("Quilometragem realizada", null, realizada.QuilometragemRealizada)
                .Comparar("Custo", null, realizada.Custo)
                .Comparar($"Odômetro do veículo {veiculo.Placa}", odometroAnterior, odometroAnterior is null ? null : realizada.QuilometragemRealizada)
                .Construir();

            await auditoria.RegistrarAsync(EntidadesAuditadas.Manutencao,
                concluiu ? AcoesAuditoria.Concluiu : AcoesAuditoria.Criou, realizada.Id,
                concluiu
                    ? $"Concluiu a manutenção #{realizada.Id} ({tipo.Nome}, veículo {veiculo.Placa}) aos {realizada.QuilometragemRealizada} km, em lote"
                    : $"Registrou {tipo.Nome} já realizada no veículo {veiculo.Placa} aos {realizada.QuilometragemRealizada} km, em lote",
                alteracoes);

            if (proxima is not null)
                await auditoria.RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Criou, proxima.Id,
                    $"Agendou {tipo.Nome} para o veículo {veiculo.Placa} {VencimentoDaManutencao.Descrever(proxima)}, ao registrar a manutenção #{realizada.Id} em lote");
        }

        private static readonly Action<ILogger, int, int, Exception?> _logIniciandoLote =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Iniciando registro em lote de manutenções realizadas do tipo {TipoId} para {Quantidade} veículos");
        private static void LogIniciandoLote(ILogger logger, int tipoId, int quantidade) => _logIniciandoLote(logger, tipoId, quantidade, null);

        private static readonly Action<ILogger, int, int, Exception?> _logLoteRegistrado =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Lote realizado do tipo {TipoId} registrado com sucesso. Manutenções {Quantidade}");
        private static void LogLoteRegistrado(ILogger logger, int tipoId, int quantidade) => _logLoteRegistrado(logger, tipoId, quantidade, null);

        private static readonly Action<ILogger, int, Exception?> _logErroNoLote =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao registrar lote de manutenções realizadas do tipo {TipoId}");
        private static void LogErroNoLote(ILogger logger, Exception ex, int tipoId) => _logErroNoLote(logger, tipoId, ex);
    }
}
