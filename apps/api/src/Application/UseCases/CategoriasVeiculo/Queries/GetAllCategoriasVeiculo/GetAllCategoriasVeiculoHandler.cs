using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.CategoriaVeiculo.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.CategoriasVeiculo.Queries.GetAllCategoriasVeiculo
{
    public sealed class GetAllCategoriasVeiculoHandler(ICategoriaVeiculoRepository repository,
                                                  ICurrentUserService currentUser,
                                                  ILogger<GetAllCategoriasVeiculoHandler> logger)
        : IQueryHandler<GetAllCategoriasVeiculoQuery, IEnumerable<CategoriaVeiculoResponse>>
    {
        public async Task<IEnumerable<CategoriaVeiculoResponse>> HandleAsync(GetAllCategoriasVeiculoQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoCategoriasDeVeiculo(logger, query.ApenasAtivos);

            var categorias = await repository.GetAllAsync(currentUser.EmpresaId, query.ApenasAtivos);

            LogForamEncontradasCategoriasDeVeiculo(logger, categorias.Count);

            return categorias.Select(c => c.ToResponse());
        }

        private static readonly Action<ILogger, bool, Exception?> _logBuscandoCategoriasDeVeiculo =
            LoggerMessage.Define<bool>(LogLevel.Information, default, "Buscando categorias de veículo | Apenas ativas {ApenasAtivos}");
        private static void LogBuscandoCategoriasDeVeiculo(ILogger logger, bool apenasAtivos) => _logBuscandoCategoriasDeVeiculo(logger, apenasAtivos, null);

        private static readonly Action<ILogger, int, Exception?> _logForamEncontradasCategoriasDeVeiculo =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Foram encontradas {Quantidade} categorias de veículo");
        private static void LogForamEncontradasCategoriasDeVeiculo(ILogger logger, int quantidade) => _logForamEncontradasCategoriasDeVeiculo(logger, quantidade, null);
    }
}
