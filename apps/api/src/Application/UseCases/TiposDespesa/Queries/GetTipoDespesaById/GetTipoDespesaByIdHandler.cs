using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.TipoDespesa.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposDespesa.Queries.GetTipoDespesaById
{
    public sealed partial class GetTipoDespesaByIdHandler(ITipoDespesaRepository repository,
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

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando tipo de despesa Id {Id}")]
        private static partial void LogBuscandoTipoDeDespesaId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Tipo de despesa nao encontrado. Id {Id}")]
        private static partial void LogTipoDeDespesaNaoEncontrado(ILogger logger, int id);
    }
}
