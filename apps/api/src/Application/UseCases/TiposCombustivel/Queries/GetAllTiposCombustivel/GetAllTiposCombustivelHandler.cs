using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.TipoCombustivel.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposCombustivel.Queries.GetAllTiposCombustivel
{
    public sealed class GetAllTiposCombustivelHandler(ITipoCombustivelRepository repository,
                                                  ICurrentUserService currentUser,
                                                  ILogger<GetAllTiposCombustivelHandler> logger)
        : IQueryHandler<GetAllTiposCombustivelQuery, IEnumerable<TipoCombustivelResponse>>
    {
        public async Task<IEnumerable<TipoCombustivelResponse>> HandleAsync(GetAllTiposCombustivelQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoTiposDeCombustivel(logger, query.ApenasAtivos);

            var tipos = await repository.GetAllAsync(currentUser.EmpresaId, query.ApenasAtivos);

            LogForamEncontradosTiposDeCombustivel(logger, tipos.Count);

            return tipos.Select(t => t.ToResponse());
        }

        private static readonly Action<ILogger, bool, Exception?> _logBuscandoTiposDeCombustivel =
            LoggerMessage.Define<bool>(LogLevel.Information, default, "Buscando tipos de combustível | Apenas ativos {ApenasAtivos}");
        private static void LogBuscandoTiposDeCombustivel(ILogger logger, bool apenasAtivos) => _logBuscandoTiposDeCombustivel(logger, apenasAtivos, null);

        private static readonly Action<ILogger, int, Exception?> _logForamEncontradosTiposDeCombustivel =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Foram encontrados {Quantidade} tipos de combustível");
        private static void LogForamEncontradosTiposDeCombustivel(ILogger logger, int quantidade) => _logForamEncontradosTiposDeCombustivel(logger, quantidade, null);
    }
}
