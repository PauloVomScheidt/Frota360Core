using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.TipoDespesa.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposDespesa.Queries.GetTipoDespesaById
{
    public sealed class GetTipoDespesaByIdHandler(ITipoDespesaRepository repository,
                                                  ICurrentUserService currentUser,
                                                  ILogger<GetTipoDespesaByIdHandler> logger)
        : IQueryHandler<GetTipoDespesaByIdQuery, TipoDespesaResponse?>
    {
        public async Task<TipoDespesaResponse?> HandleAsync(GetTipoDespesaByIdQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoTipoDeDespesaId(logger, query.Id);

            var tipo = await repository.GetByIdAsync(query.Id, currentUser.EmpresaId);

            if (tipo is null)
            {
                LogTipoDeDespesaNaoEncontrado(logger, query.Id);
                return null;
            }

            return tipo.ToResponse();
        }

        private static readonly Action<ILogger, int, Exception?> _logBuscandoTipoDeDespesaId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Buscando tipo de despesa Id {Id}");
        private static void LogBuscandoTipoDeDespesaId(ILogger logger, int id) => _logBuscandoTipoDeDespesaId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTipoDeDespesaNaoEncontrado =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tipo de despesa nao encontrado. Id {Id}");
        private static void LogTipoDeDespesaNaoEncontrado(ILogger logger, int id) => _logTipoDeDespesaNaoEncontrado(logger, id, null);
    }
}
