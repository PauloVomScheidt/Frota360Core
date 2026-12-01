using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Manutencoes.Queries.GetManutencaoById
{
    public sealed class GetManutencaoByIdHandler(IManutencaoRepository repository, ICurrentUserService currentUser, ILogger<GetManutencaoByIdHandler> logger)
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

        private static readonly Action<ILogger, int, Exception?> _logBuscandoManutencaoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Buscando manutenção Id {Id}");
        private static void LogBuscandoManutencaoId(ILogger logger, int id) => _logBuscandoManutencaoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logManutencaoNaoEncontrada =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Manutenção não encontrada. Id {Id}");
        private static void LogManutencaoNaoEncontrada(ILogger logger, int id) => _logManutencaoNaoEncontrada(logger, id, null);
    }
}
