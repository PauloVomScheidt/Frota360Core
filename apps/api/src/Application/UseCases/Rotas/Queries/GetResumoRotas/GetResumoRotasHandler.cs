using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Rota.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Rotas.Queries.GetResumoRotas
{
    public sealed partial class GetResumoRotasHandler(IRotaRepository repository,
                                              ICurrentUserService currentUser,
                                              ILogger<GetResumoRotasHandler> logger)
        : IQueryHandler<GetResumoRotasQuery, ResumoRotasResponse>
    {
        public async Task<ResumoRotasResponse> HandleAsync(
            GetResumoRotasQuery query, CancellationToken cancellationToken = default)
        {
            LogResumindoRotasEncerradas(logger, query.De, query.Ate);

            if (query.Ate < query.De)
                throw new InvalidOperationException("A data final do período não pode ser anterior à inicial.");

            // O motorista vê só o próprio km: o recorte sai do token, nunca da query string.
            var motoristaId = currentUser.EhMotorista() ? currentUser.UsuarioId : (int?)null;

            var resumo = await repository.ResumirEncerradasAsync(currentUser.EmpresaId, query.De, query.Ate, motoristaId);

            LogResumo(logger, resumo.Quantidade, resumo.KmTotal);

            return new ResumoRotasResponse { Quantidade = resumo.Quantidade, KmTotal = resumo.KmTotal };
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Resumindo rotas encerradas | De {De} | Até {Ate}")]
        private static partial void LogResumindoRotasEncerradas(ILogger logger, DateTime de, DateTime ate);

        [LoggerMessage(Level = LogLevel.Information, Message = "Resumo: {Quantidade} rotas encerradas somando {KmTotal} km")]
        private static partial void LogResumo(ILogger logger, int quantidade, int kmTotal);
    }
}
