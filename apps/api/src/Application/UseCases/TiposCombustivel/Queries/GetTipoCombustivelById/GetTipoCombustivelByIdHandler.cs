using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.TipoCombustivel.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposCombustivel.Queries.GetTipoCombustivelById
{
    public sealed class GetTipoCombustivelByIdHandler(ITipoCombustivelRepository repository,
                                                  ICurrentUserService currentUser,
                                                  ILogger<GetTipoCombustivelByIdHandler> logger)
        : IQueryHandler<GetTipoCombustivelByIdQuery, TipoCombustivelResponse?>
    {
        public async Task<TipoCombustivelResponse?> HandleAsync(GetTipoCombustivelByIdQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoTipoDeCombustivelId(logger, query.Id);

            var tipo = await repository.GetByIdAsync(query.Id, currentUser.EmpresaId);

            if (tipo is null)
            {
                LogTipoDeCombustivelNaoEncontrado(logger, query.Id);
                return null;
            }

            return tipo.ToResponse();
        }

        private static readonly Action<ILogger, int, Exception?> _logBuscandoTipoDeCombustivelId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Buscando tipo de combustível Id {Id}");
        private static void LogBuscandoTipoDeCombustivelId(ILogger logger, int id) => _logBuscandoTipoDeCombustivelId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTipoDeCombustivelNaoEncontrado =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tipo de combustível nao encontrado. Id {Id}");
        private static void LogTipoDeCombustivelNaoEncontrado(ILogger logger, int id) => _logTipoDeCombustivelNaoEncontrado(logger, id, null);
    }
}
