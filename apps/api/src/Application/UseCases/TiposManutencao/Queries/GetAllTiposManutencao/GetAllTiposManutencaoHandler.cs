using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.TipoManutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposManutencao.Queries.GetAllTiposManutencao
{
    public sealed class GetAllTiposManutencaoHandler(ITipoManutencaoRepository repository, ICurrentUserService currentUser, ILogger<GetAllTiposManutencaoHandler> logger)
        : IQueryHandler<GetAllTiposManutencaoQuery, IEnumerable<TipoManutencaoResponse>>
    {
        public async Task<IEnumerable<TipoManutencaoResponse>> HandleAsync(GetAllTiposManutencaoQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoTiposDeManutencao(logger, query.ApenasAtivos);

            var tipos = await repository.GetAllAsync(currentUser.EmpresaId, query.ApenasAtivos);

            LogForamEncontradosTiposDeManutencao(logger, tipos.Count);

            return tipos.Select(t => t.ToResponse());
        }

        private static readonly Action<ILogger, bool, Exception?> _logBuscandoTiposDeManutencao =
            LoggerMessage.Define<bool>(LogLevel.Information, default, "Buscando tipos de manutenção | ApenasAtivos {ApenasAtivos}");
        private static void LogBuscandoTiposDeManutencao(ILogger logger, bool apenasAtivos) => _logBuscandoTiposDeManutencao(logger, apenasAtivos, null);

        private static readonly Action<ILogger, int, Exception?> _logForamEncontradosTiposDeManutencao =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Foram encontrados {QuantidadeTipos} tipos de manutenção");
        private static void LogForamEncontradosTiposDeManutencao(ILogger logger, int quantidadeTipos) => _logForamEncontradosTiposDeManutencao(logger, quantidadeTipos, null);
    }
}
