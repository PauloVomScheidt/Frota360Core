using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Custo.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Custos.Queries.GetCustos
{
    public sealed partial class GetCustosHandler(ICustoRepository repository,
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

        [LoggerMessage(Level = LogLevel.Information, Message = "Consultando custos | Página {Pagina} | Veículo {VeiculoId} | Motorista {MotoristaId} | Origem {Origem} | De {De} | Até {Ate}")]
        private static partial void LogConsultandoCustos(ILogger logger, int pagina, int? veiculoId, int? motoristaId, string origem, DateTime? de, DateTime? ate);

        [LoggerMessage(Level = LogLevel.Information, Message = "Custos consultados. {Quantidade} lançamentos na página, {Total} no total")]
        private static partial void LogCustosConsultados(ILogger logger, int quantidade, int total);

        [LoggerMessage(Level = LogLevel.Error, Message = "Erro ao consultar custos")]
        private static partial void LogErroAoConsultarCustos(ILogger logger, Exception ex);
    }
}
