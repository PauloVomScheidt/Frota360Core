using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Rota.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Rotas.Queries.GetAllRotas
{
    public sealed partial class GetAllRotasHandler(IRotaRepository repository,
                                           ICurrentUserService currentUser,
                                           ILogger<GetAllRotasHandler> logger)
        : IQueryHandler<GetAllRotasQuery, ResultadoPaginado<RotaResponse>>
    {
        public async Task<ResultadoPaginado<RotaResponse>> HandleAsync(
            GetAllRotasQuery query, CancellationToken cancellationToken = default)
        {
            var f = query.Filtro;

            LogBuscandoRotas(logger, f.Pagina, f.Ativo);

            var (itens, total) = await repository.ConsultarAsync(
                currentUser.EmpresaId, new FiltroRota(f.Pagina, f.TamanhoPagina, f.Ativo));

            LogForamEncontradasRotasNaPaginaNoTotal(logger, itens.Count, total);

            return new ResultadoPaginado<RotaResponse>
            {
                Itens = itens.Select(r => r.ToResponse()),
                Pagina = f.Pagina,
                TamanhoPagina = f.TamanhoPagina,
                Total = total
            };
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando rotas | Página {Pagina} | Ativo {Ativo}")]
        private static partial void LogBuscandoRotas(ILogger logger, int pagina, bool? ativo);

        [LoggerMessage(Level = LogLevel.Information, Message = "Foram encontradas {Quantidade} rotas na página, {Total} no total")]
        private static partial void LogForamEncontradasRotasNaPaginaNoTotal(ILogger logger, int quantidade, int total);
    }
}
