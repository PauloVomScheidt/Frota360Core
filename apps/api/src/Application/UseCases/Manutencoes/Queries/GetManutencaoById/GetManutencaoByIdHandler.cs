using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Manutencoes.Queries.GetManutencaoById
{
    public sealed partial class GetManutencaoByIdHandler(IManutencaoRepository repository, ICurrentUserService currentUser, ILogger<GetManutencaoByIdHandler> logger)
        : IQueryHandler<GetManutencaoByIdQuery, ManutencaoResponse?>
    {
        public async Task<ManutencaoResponse?> HandleAsync(GetManutencaoByIdQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoManutencaoId(logger, query.Id);

            var manutencao = await repository.GetByIdAsync(query.Id, currentUser.EmpresaId);

            if (manutencao is null)
            {
                LogManutencaoNaoEncontrada(logger, query.Id);
                return null;
            }

            return manutencao.ToResponse().SemCustoParaMotorista(currentUser);
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando manutenção Id {Id}")]
        private static partial void LogBuscandoManutencaoId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Manutenção não encontrada. Id {Id}")]
        private static partial void LogManutencaoNaoEncontrada(ILogger logger, int id);
    }
}
