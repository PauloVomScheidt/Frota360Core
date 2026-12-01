using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Veiculo.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Veiculos;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Veiculos.Queries.GetAllVeiculos
{
    public sealed partial class GetAllVeiculosHandler(IVeiculoRepository repository,
                                              IRotaRepository rotaRepository,
                                              ICurrentUserService currentUser,
                                              ILogger<GetAllVeiculosHandler> logger)
        : IQueryHandler<GetAllVeiculosQuery, IEnumerable<VeiculoResponse>>
    {
        public async Task<IEnumerable<VeiculoResponse>> HandleAsync(GetAllVeiculosQuery query, CancellationToken cancellationToken = default)
        {
            try
            {
                LogBuscandoTodosOsVeiculos(logger);

                var veiculos = await repository.GetAllAsync(currentUser.EmpresaId);

                // Uma consulta para a lista inteira, não uma por veículo.
                var emRota = (await rotaRepository.GetVeiculosEmRotaAsync(currentUser.EmpresaId)).ToHashSet();

                LogForamEncontradosVeiculosEmRota(logger, veiculos.Count, emRota.Count);

                return veiculos.Select(v => v.ToResponse(emRota.Contains(v.Id)));
            }
            catch (Exception ex)
            {
                LogErroAoBuscarTodosOsVeiculos(logger, ex);
                throw;
            }
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando todos os veículos")]
        private static partial void LogBuscandoTodosOsVeiculos(ILogger logger);

        [LoggerMessage(Level = LogLevel.Information, Message = "Foram encontrados {QuantidadeVeiculos} veículos, {QuantidadeEmRota} em rota")]
        private static partial void LogForamEncontradosVeiculosEmRota(ILogger logger, int quantidadeVeiculos, int quantidadeEmRota);

        [LoggerMessage(Level = LogLevel.Error, Message = "Erro ao buscar todos os veículos")]
        private static partial void LogErroAoBuscarTodosOsVeiculos(ILogger logger, Exception ex);
    }
}
