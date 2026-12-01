using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Veiculo.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Veiculos.Queries.GetVeiculoById
{
    public sealed partial class GetVeiculoByIdHandler(IVeiculoRepository repository,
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

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando veículo Id {Id}")]
        private static partial void LogBuscandoVeiculoId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Veículo não encontrado. Id {Id}")]
        private static partial void LogVeiculoNaoEncontrado(ILogger logger, int id);
    }
}
