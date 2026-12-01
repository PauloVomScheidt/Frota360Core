using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Posto.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Postos.Queries.GetPostoById
{
    public sealed partial class GetPostoByIdHandler(IPostoRepository repository,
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

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando posto Id {Id}")]
        private static partial void LogBuscandoPostoId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Posto nao encontrado. Id {Id}")]
        private static partial void LogPostoNaoEncontrado(ILogger logger, int id);
    }
}
