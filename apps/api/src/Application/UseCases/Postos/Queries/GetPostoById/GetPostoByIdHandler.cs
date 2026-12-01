using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Posto.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Postos.Queries.GetPostoById
{
    public sealed class GetPostoByIdHandler(IPostoRepository repository,
                                            ICurrentUserService currentUser,
                                            ILogger<GetPostoByIdHandler> logger)
        : IQueryHandler<GetPostoByIdQuery, PostoResponse?>
    {
        public async Task<PostoResponse?> HandleAsync(GetPostoByIdQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoPostoId(logger, query.Id);

            var posto = await repository.GetByIdAsync(query.Id, currentUser.EmpresaId);

            if (posto is null)
            {
                LogPostoNaoEncontrado(logger, query.Id);
                return null;
            }

            return posto.ToResponse();
        }

        private static readonly Action<ILogger, int, Exception?> _logBuscandoPostoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Buscando posto Id {Id}");
        private static void LogBuscandoPostoId(ILogger logger, int id) => _logBuscandoPostoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logPostoNaoEncontrado =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Posto nao encontrado. Id {Id}");
        private static void LogPostoNaoEncontrado(ILogger logger, int id) => _logPostoNaoEncontrado(logger, id, null);
    }
}
