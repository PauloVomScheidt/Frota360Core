using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.TipoManutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposManutencao.Queries.GetTipoManutencaoById
{
    public sealed class GetTipoManutencaoByIdHandler(ITipoManutencaoRepository repository, ICurrentUserService currentUser, ILogger<GetTipoManutencaoByIdHandler> logger)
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

        private static readonly Action<ILogger, int, Exception?> _logBuscandoTipoDeManutencaoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Buscando tipo de manutenção Id {Id}");
        private static void LogBuscandoTipoDeManutencaoId(ILogger logger, int id) => _logBuscandoTipoDeManutencaoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTipoDeManutencaoNaoEncontrado =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tipo de manutenção não encontrado. Id {Id}");
        private static void LogTipoDeManutencaoNaoEncontrado(ILogger logger, int id) => _logTipoDeManutencaoNaoEncontrado(logger, id, null);
    }
}
