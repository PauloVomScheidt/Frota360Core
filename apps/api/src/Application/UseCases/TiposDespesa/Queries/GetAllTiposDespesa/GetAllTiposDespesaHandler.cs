using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.TipoDespesa.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposDespesa.Queries.GetAllTiposDespesa
{
    public sealed class GetAllTiposDespesaHandler(ITipoDespesaRepository repository,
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

        private static readonly Action<ILogger, bool, Exception?> _logBuscandoTiposDeDespesa =
            LoggerMessage.Define<bool>(LogLevel.Information, default, "Buscando tipos de despesa | Apenas ativos {ApenasAtivos}");
        private static void LogBuscandoTiposDeDespesa(ILogger logger, bool apenasAtivos) => _logBuscandoTiposDeDespesa(logger, apenasAtivos, null);

        private static readonly Action<ILogger, int, Exception?> _logForamEncontradosTiposDeDespesa =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Foram encontrados {Quantidade} tipos de despesa");
        private static void LogForamEncontradosTiposDeDespesa(ILogger logger, int quantidade) => _logForamEncontradosTiposDeDespesa(logger, quantidade, null);
    }
}
