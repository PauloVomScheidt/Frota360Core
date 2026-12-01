using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Rota.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Rotas.Queries.GetAllRotas
{
    public sealed class GetAllRotasHandler(IRotaRepository repository,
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

        private static readonly Action<ILogger, int, bool?, Exception?> _logBuscandoRotas =
            LoggerMessage.Define<int, bool?>(LogLevel.Information, default, "Buscando rotas | Página {Pagina} | Ativo {Ativo}");
        private static void LogBuscandoRotas(ILogger logger, int pagina, bool? ativo) => _logBuscandoRotas(logger, pagina, ativo, null);

        private static readonly Action<ILogger, int, int, Exception?> _logForamEncontradasRotasNaPaginaNoTotal =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Foram encontradas {Quantidade} rotas na página, {Total} no total");
        private static void LogForamEncontradasRotasNaPaginaNoTotal(ILogger logger, int quantidade, int total) => _logForamEncontradasRotasNaPaginaNoTotal(logger, quantidade, total, null);
    }
}
