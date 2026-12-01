using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Posto.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Postos.Queries.GetAllPostos
{
    public sealed class GetAllPostosHandler(IPostoRepository repository,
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

        private static readonly Action<ILogger, bool, Exception?> _logBuscandoPostos =
            LoggerMessage.Define<bool>(LogLevel.Information, default, "Buscando postos | Apenas ativos {ApenasAtivos}");
        private static void LogBuscandoPostos(ILogger logger, bool apenasAtivos) => _logBuscandoPostos(logger, apenasAtivos, null);

        private static readonly Action<ILogger, int, Exception?> _logForamEncontradosPostos =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Foram encontrados {Quantidade} postos");
        private static void LogForamEncontradosPostos(ILogger logger, int quantidade) => _logForamEncontradosPostos(logger, quantidade, null);
    }
}
