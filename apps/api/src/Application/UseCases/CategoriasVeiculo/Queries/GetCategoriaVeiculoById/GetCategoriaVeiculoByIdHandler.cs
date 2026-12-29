using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.CategoriaVeiculo.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.CategoriasVeiculo.Queries.GetCategoriaVeiculoById
{
    public sealed class GetCategoriaVeiculoByIdHandler(ICategoriaVeiculoRepository repository,
                                                  ICurrentUserService currentUser,
                                                  ILogger<GetCategoriaVeiculoByIdHandler> logger)
        : IQueryHandler<GetCategoriaVeiculoByIdQuery, CategoriaVeiculoResponse?>
    {
        public async Task<CategoriaVeiculoResponse?> HandleAsync(GetCategoriaVeiculoByIdQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoCategoriaDeVeiculoId(logger, query.Id);

            var categoria = await repository.GetByIdAsync(query.Id, currentUser.EmpresaId);

            if (categoria is null)
            {
                LogCategoriaDeVeiculoNaoEncontrada(logger, query.Id);
                return null;
            }

            return categoria.ToResponse();
        }

        private static readonly Action<ILogger, int, Exception?> _logBuscandoCategoriaDeVeiculoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Buscando categoria de veículo Id {Id}");
        private static void LogBuscandoCategoriaDeVeiculoId(ILogger logger, int id) => _logBuscandoCategoriaDeVeiculoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logCategoriaDeVeiculoNaoEncontrada =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Categoria de veículo não encontrada. Id {Id}");
        private static void LogCategoriaDeVeiculoNaoEncontrada(ILogger logger, int id) => _logCategoriaDeVeiculoNaoEncontrada(logger, id, null);
    }
}
