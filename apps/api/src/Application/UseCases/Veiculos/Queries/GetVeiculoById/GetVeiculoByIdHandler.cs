using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Veiculo.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Veiculos.Queries.GetVeiculoById
{
    public sealed class GetVeiculoByIdHandler(IVeiculoRepository repository,
                                              IRotaRepository rotaRepository,
                                              ICurrentUserService currentUser,
                                              ILogger<GetVeiculoByIdHandler> logger)
        : IQueryHandler<GetVeiculoByIdQuery, VeiculoResponse?>
    {
        public async Task<VeiculoResponse?> HandleAsync(GetVeiculoByIdQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoVeiculoId(logger, query.Id);

            var veiculo = await repository.GetByIdAsync(query.Id, currentUser.EmpresaId);

            if (veiculo is null)
            {
                LogVeiculoNaoEncontrado(logger, query.Id);
                return null;
            }

            var emRota = await rotaRepository.ExisteRotaAtivaComVeiculoAsync(currentUser.EmpresaId, veiculo.Id);

            return veiculo.ToResponse(emRota);
        }

        private static readonly Action<ILogger, int, Exception?> _logBuscandoVeiculoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Buscando veículo Id {Id}");
        private static void LogBuscandoVeiculoId(ILogger logger, int id) => _logBuscandoVeiculoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logVeiculoNaoEncontrado =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Veículo não encontrado. Id {Id}");
        private static void LogVeiculoNaoEncontrado(ILogger logger, int id) => _logVeiculoNaoEncontrado(logger, id, null);
    }
}
