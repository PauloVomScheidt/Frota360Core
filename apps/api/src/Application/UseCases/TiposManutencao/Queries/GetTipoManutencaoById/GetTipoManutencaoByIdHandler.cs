using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.TipoManutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposManutencao.Queries.GetTipoManutencaoById
{
    public sealed partial class GetTipoManutencaoByIdHandler(ITipoManutencaoRepository repository, ICurrentUserService currentUser, ILogger<GetTipoManutencaoByIdHandler> logger)
        : IQueryHandler<GetTipoManutencaoByIdQuery, TipoManutencaoResponse?>
    {
        public async Task<TipoManutencaoResponse?> HandleAsync(GetTipoManutencaoByIdQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoTipoDeManutencaoId(logger, query.Id);

            var tipo = await repository.GetByIdAsync(query.Id, currentUser.EmpresaId);

            if (tipo is null)
            {
                LogTipoDeManutencaoNaoEncontrado(logger, query.Id);
                return null;
            }

            return tipo.ToResponse();
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando tipo de manutenção Id {Id}")]
        private static partial void LogBuscandoTipoDeManutencaoId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Tipo de manutenção não encontrado. Id {Id}")]
        private static partial void LogTipoDeManutencaoNaoEncontrado(ILogger logger, int id);
    }
}
