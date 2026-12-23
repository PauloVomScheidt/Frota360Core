using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Manutencoes.Commands.AgendarLote
{
    public sealed class AgendarLoteHandler(IManutencaoRepository repository,
                                           IVeiculoRepository veiculoRepository,
                                           ITipoManutencaoRepository tipoRepository,
                                           ICurrentUserService currentUser,
                                           IAuditoriaService auditoria,
                                           ILogger<AgendarLoteHandler> logger)
        : ICommandHandler<AgendarLoteCommand, LoteDeManutencoesResponse>
    {
        public async Task<LoteDeManutencoesResponse> HandleAsync(AgendarLoteCommand command, CancellationToken cancellationToken = default)
        {
            var request = command.Data;

            try
            {
                LogIniciandoLote(logger, request.TipoManutencaoId, request.Itens.Count);

                var tipo = await RegrasDeLote.ExigirTipoAsync(tipoRepository, request.TipoManutencaoId, currentUser.EmpresaId);
                var veiculos = await RegrasDeLote.ExigirVeiculosAsync(
                    veiculoRepository, [.. request.Itens.Select(i => i.VeiculoId)], currentUser.EmpresaId);
                var pendentes = (await repository.ListarPendentesAsync(currentUser.EmpresaId)).ToList();

                var novas = new List<Manutencao>();
                foreach (var item in request.Itens)
                {
                    RegrasDeLote.ExigirAgendavel(
                        veiculos[item.VeiculoId], tipo, item.QuilometragemPrevista, request.DataPrevista, pendentes);

                    novas.Add(new Manutencao
                    {
                        EmpresaId = currentUser.EmpresaId,
                        VeiculoId = item.VeiculoId,
                        TipoManutencaoId = tipo.Id,
                        QuilometragemPrevista = item.QuilometragemPrevista,
                        DataPrevista = request.DataPrevista,
                        Status = StatusManutencao.Pendente,
                        Observacao = request.Observacao,
                        DataInclusao = DateTime.Now
                    });
                }

                await repository.GravarLoteAsync(novas);
                LogLoteAgendado(logger, tipo.Id, novas.Count);

                foreach (var nova in novas)
                    await auditoria.RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Criou, nova.Id,
                        $"Agendou {tipo.Nome} para o veículo {veiculos[nova.VeiculoId].Placa} {VencimentoDaManutencao.Descrever(nova)}, em lote");

                return new LoteDeManutencoesResponse { Quantidade = novas.Count };
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroNoLote(logger, ex, request.TipoManutencaoId);
                throw;
            }
        }

        private static readonly Action<ILogger, int, int, Exception?> _logIniciandoLote =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Iniciando agendamento em lote do tipo {TipoId} para {Quantidade} veículos");
        private static void LogIniciandoLote(ILogger logger, int tipoId, int quantidade) => _logIniciandoLote(logger, tipoId, quantidade, null);

        private static readonly Action<ILogger, int, int, Exception?> _logLoteAgendado =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Lote do tipo {TipoId} agendado com sucesso. Manutenções {Quantidade}");
        private static void LogLoteAgendado(ILogger logger, int tipoId, int quantidade) => _logLoteAgendado(logger, tipoId, quantidade, null);

        private static readonly Action<ILogger, int, Exception?> _logErroNoLote =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao agendar lote de manutenções do tipo {TipoId}");
        private static void LogErroNoLote(ILogger logger, Exception ex, int tipoId) => _logErroNoLote(logger, tipoId, ex);
    }
}
