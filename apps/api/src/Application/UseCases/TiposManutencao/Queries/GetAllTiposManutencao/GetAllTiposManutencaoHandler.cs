using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.TipoManutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposManutencao.Queries.GetAllTiposManutencao
{
    public sealed partial class GetAllTiposManutencaoHandler(ITipoManutencaoRepository repository, ICurrentUserService currentUser, ILogger<GetAllTiposManutencaoHandler> logger)
        : IQueryHandler<GetAllTiposManutencaoQuery, IEnumerable<TipoManutencaoResponse>>
    {
        public async Task<IEnumerable<TipoManutencaoResponse>> HandleAsync(GetAllTiposManutencaoQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoTiposDeManutencao(logger, query.ApenasAtivos);

            var tipos = await repository.GetAllAsync(currentUser.EmpresaId, query.ApenasAtivos);

            LogForamEncontradosTiposDeManutencao(logger, tipos.Count);

            return tipos.Select(t => t.ToResponse());
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando tipos de manutenção | ApenasAtivos {ApenasAtivos}")]
        private static partial void LogBuscandoTiposDeManutencao(ILogger logger, bool apenasAtivos);

        [LoggerMessage(Level = LogLevel.Information, Message = "Foram encontrados {QuantidadeTipos} tipos de manutenção")]
        private static partial void LogForamEncontradosTiposDeManutencao(ILogger logger, int quantidadeTipos);
    }
}
