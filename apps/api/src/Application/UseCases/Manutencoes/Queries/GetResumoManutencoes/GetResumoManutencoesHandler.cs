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
    public sealed class GetResumoManutencoesHandler(IManutencaoRepository repository,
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

        private static readonly Action<ILogger, Exception?> _logResumindoManutencoesPendentes =
            LoggerMessage.Define(LogLevel.Information, default, "Resumindo manutenções pendentes");
        private static void LogResumindoManutencoesPendentes(ILogger logger) => _logResumindoManutencoesPendentes(logger, null);

        private static readonly Action<ILogger, int, int, int, Exception?> _logResumo =
            LoggerMessage.Define<int, int, int>(LogLevel.Information, default, "Resumo: {Atrasadas} atrasadas e {Vencendo} vencendo de {Pendentes} pendentes");
        private static void LogResumo(ILogger logger, int atrasadas, int vencendo, int pendentes) => _logResumo(logger, atrasadas, vencendo, pendentes, null);

        private static readonly Action<ILogger, Exception?> _logErroAoResumirManutencoesPendentes =
            LoggerMessage.Define(LogLevel.Error, default, "Erro ao resumir manutenções pendentes");
        private static void LogErroAoResumirManutencoesPendentes(ILogger logger, Exception ex) => _logErroAoResumirManutencoesPendentes(logger, ex);
    }
}
