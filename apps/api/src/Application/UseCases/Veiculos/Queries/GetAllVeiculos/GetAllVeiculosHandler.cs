using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Veiculo.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Veiculos;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Veiculos.Queries.GetAllVeiculos
{
    public sealed class GetAllVeiculosHandler(IVeiculoRepository repository,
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

                return veiculos.Select(v => v.ToResponse(emRota.Contains(v.Id), v.Categoria?.Nome));
            }
            catch (Exception ex)
            {
                LogErroAoBuscarTodosOsVeiculos(logger, ex);
                throw;
            }
        }

        private static readonly Action<ILogger, Exception?> _logBuscandoTodosOsVeiculos =
            LoggerMessage.Define(LogLevel.Information, default, "Buscando todos os veículos");
        private static void LogBuscandoTodosOsVeiculos(ILogger logger) => _logBuscandoTodosOsVeiculos(logger, null);

        private static readonly Action<ILogger, int, int, Exception?> _logForamEncontradosVeiculosEmRota =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Foram encontrados {QuantidadeVeiculos} veículos, {QuantidadeEmRota} em rota");
        private static void LogForamEncontradosVeiculosEmRota(ILogger logger, int quantidadeVeiculos, int quantidadeEmRota) => _logForamEncontradosVeiculosEmRota(logger, quantidadeVeiculos, quantidadeEmRota, null);

        private static readonly Action<ILogger, Exception?> _logErroAoBuscarTodosOsVeiculos =
            LoggerMessage.Define(LogLevel.Error, default, "Erro ao buscar todos os veículos");
        private static void LogErroAoBuscarTodosOsVeiculos(ILogger logger, Exception ex) => _logErroAoBuscarTodosOsVeiculos(logger, ex);
    }
}
