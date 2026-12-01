using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Custo.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Custos.Queries.GetCustos
{
    public sealed class GetCustosHandler(ICustoRepository repository,
                                         ICurrentUserService currentUser,
                                         ILogger<GetCustosHandler> logger)
        : IQueryHandler<GetCustosQuery, ResultadoPaginado<LancamentoCustoResponse>>
    {
        public async Task<ResultadoPaginado<LancamentoCustoResponse>> HandleAsync(
            GetCustosQuery query, CancellationToken cancellationToken = default)
        {
            var request = query.Data;

            LogConsultandoCustos(logger, request.Pagina, request.VeiculoId, request.MotoristaId, request.Origem, request.De, request.Ate);

            try
            {
                var (itens, total) = await repository.ConsultarAsync(
                    currentUser.EmpresaId, request.ParaFiltro(), request.Pagina, request.TamanhoPagina);

                LogCustosConsultados(logger, itens.Count, total);

                return new ResultadoPaginado<LancamentoCustoResponse>
                {
                    Itens = itens.Select(l => l.ToResponse()),
                    Pagina = request.Pagina,
                    TamanhoPagina = request.TamanhoPagina,
                    Total = total
                };
            }
            catch (Exception ex)
            {
                LogErroAoConsultarCustos(logger, ex);
                throw;
            }
        }

        private static readonly Action<ILogger, int, int?, int?, string?, DateTime?, DateTime?, Exception?> _logConsultandoCustos =
            LoggerMessage.Define<int, int?, int?, string?, DateTime?, DateTime?>(LogLevel.Information, default, "Consultando custos | Página {Pagina} | Veículo {VeiculoId} | Motorista {MotoristaId} | Origem {Origem} | De {De} | Até {Ate}");
        private static void LogConsultandoCustos(ILogger logger, int pagina, int? veiculoId, int? motoristaId, string? origem, DateTime? de, DateTime? ate) => _logConsultandoCustos(logger, pagina, veiculoId, motoristaId, origem, de, ate, null);

        private static readonly Action<ILogger, int, int, Exception?> _logCustosConsultados =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Custos consultados. {Quantidade} lançamentos na página, {Total} no total");
        private static void LogCustosConsultados(ILogger logger, int quantidade, int total) => _logCustosConsultados(logger, quantidade, total, null);

        private static readonly Action<ILogger, Exception?> _logErroAoConsultarCustos =
            LoggerMessage.Define(LogLevel.Error, default, "Erro ao consultar custos");
        private static void LogErroAoConsultarCustos(ILogger logger, Exception ex) => _logErroAoConsultarCustos(logger, ex);
    }
}
