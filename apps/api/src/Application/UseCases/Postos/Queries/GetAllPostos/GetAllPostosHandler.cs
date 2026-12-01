using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Posto.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Postos.Queries.GetAllPostos
{
    public sealed partial class GetAllPostosHandler(IPostoRepository repository,
                                            ICurrentUserService currentUser,
                                            ILogger<GetAllPostosHandler> logger)
        : IQueryHandler<GetAllPostosQuery, IEnumerable<PostoResponse>>
    {
        public async Task<IEnumerable<PostoResponse>> HandleAsync(GetAllPostosQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoPostos(logger, query.ApenasAtivos);

            var postos = await repository.GetAllAsync(currentUser.EmpresaId, query.ApenasAtivos);

            LogForamEncontradosPostos(logger, postos.Count);

            return postos.Select(p => p.ToResponse());
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando postos | Apenas ativos {ApenasAtivos}")]
        private static partial void LogBuscandoPostos(ILogger logger, bool apenasAtivos);

        [LoggerMessage(Level = LogLevel.Information, Message = "Foram encontrados {Quantidade} postos")]
        private static partial void LogForamEncontradosPostos(ILogger logger, int quantidade);
    }
}
