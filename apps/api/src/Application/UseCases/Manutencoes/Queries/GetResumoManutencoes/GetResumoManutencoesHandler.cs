using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Manutencoes.Queries.GetResumoManutencoes
{
    /// <summary>
    /// "Atrasada" e "km restantes" só existem depois do <c>ToResponse()</c>, que compara com o
    /// odômetro atual — não há coluna para filtrar no banco. Por isso a contagem é feita sobre as
    /// pendentes em memória, um conjunto limitado pela frota.
    /// </summary>
    public sealed partial class GetResumoManutencoesHandler(IManutencaoRepository repository,
                                                    ICurrentUserService currentUser,
                                                    ILogger<GetResumoManutencoesHandler> logger)
        : IQueryHandler<GetResumoManutencoesQuery, ResumoManutencoesResponse>
    {
        public async Task<ResumoManutencoesResponse> HandleAsync(
            GetResumoManutencoesQuery query, CancellationToken cancellationToken = default)
        {
            try
            {
                LogResumindoManutencoesPendentes(logger);

                var pendentes = (await repository.ListarPendentesAsync(currentUser.EmpresaId))
                    .Select(m => m.ToResponse())
                    .ToList();

                var atrasadas = pendentes.Where(m => m.Atrasada).ToList();
                var vencendo = pendentes
                    .Where(m => !m.Atrasada && m.KmRestantes <= RegrasDeManutencao.FaixaAvisoKm)
                    .ToList();

                LogResumo(logger, atrasadas.Count, vencendo.Count, pendentes.Count);

                return new ResumoManutencoesResponse
                {
                    Atrasadas = atrasadas.Count,
                    Vencendo = vencendo.Count,
                    Urgentes = atrasadas.OrderBy(m => m.KmRestantes).ThenBy(m => m.Id)
                        .Concat(vencendo.OrderBy(m => m.KmRestantes).ThenBy(m => m.Id))
                        .Take(RegrasDeManutencao.LimiteUrgentes)
                        .ToList()
                };
            }
            catch (Exception ex)
            {
                LogErroAoResumirManutencoesPendentes(logger, ex);
                throw;
            }
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Resumindo manutenções pendentes")]
        private static partial void LogResumindoManutencoesPendentes(ILogger logger);

        [LoggerMessage(Level = LogLevel.Information, Message = "Resumo: {Atrasadas} atrasadas e {Vencendo} vencendo de {Pendentes} pendentes")]
        private static partial void LogResumo(ILogger logger, int atrasadas, int vencendo, int pendentes);

        [LoggerMessage(Level = LogLevel.Error, Message = "Erro ao resumir manutenções pendentes")]
        private static partial void LogErroAoResumirManutencoesPendentes(ILogger logger, Exception ex);
    }
}
