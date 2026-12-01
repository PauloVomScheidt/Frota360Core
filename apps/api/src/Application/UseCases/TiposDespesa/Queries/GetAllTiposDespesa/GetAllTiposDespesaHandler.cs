using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.TipoDespesa.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposDespesa.Queries.GetAllTiposDespesa
{
    public sealed partial class GetAllTiposDespesaHandler(ITipoDespesaRepository repository,
                                                  ICurrentUserService currentUser,
                                                  ILogger<GetAllTiposDespesaHandler> logger)
        : IQueryHandler<GetAllTiposDespesaQuery, IEnumerable<TipoDespesaResponse>>
    {
        public async Task<IEnumerable<TipoDespesaResponse>> HandleAsync(GetAllTiposDespesaQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoTiposDeDespesa(logger, query.ApenasAtivos);

            var tipos = await repository.GetAllAsync(currentUser.EmpresaId, query.ApenasAtivos);

            LogForamEncontradosTiposDeDespesa(logger, tipos.Count);

            return tipos.Select(t => t.ToResponse());
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando tipos de despesa | Apenas ativos {ApenasAtivos}")]
        private static partial void LogBuscandoTiposDeDespesa(ILogger logger, bool apenasAtivos);

        [LoggerMessage(Level = LogLevel.Information, Message = "Foram encontrados {Quantidade} tipos de despesa")]
        private static partial void LogForamEncontradosTiposDeDespesa(ILogger logger, int quantidade);
    }
}
