using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Rota.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Rotas.Queries.GetRotaById
{
    public sealed class GetRotaByIdHandler(IRotaRepository repository, ICurrentUserService currentUser, ILogger<GetRotaByIdHandler> logger)
        : IQueryHandler<GetRotaByIdQuery, RotaResponse?>
    {
        public async Task<RotaResponse?> HandleAsync(GetRotaByIdQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoRotaId(logger, query.Id);

            var rota = await repository.GetByIdAsync(query.Id, currentUser.EmpresaId);

            if (rota is null)
            {
                LogRotaNaoEncontrada(logger, query.Id);
                return null;
            }

            return rota.ToResponse();
        }

        private static readonly Action<ILogger, int, Exception?> _logBuscandoRotaId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Buscando rota Id {Id}");
        private static void LogBuscandoRotaId(ILogger logger, int id) => _logBuscandoRotaId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logRotaNaoEncontrada =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Rota não encontrada. Id {Id}");
        private static void LogRotaNaoEncontrada(ILogger logger, int id) => _logRotaNaoEncontrada(logger, id, null);
    }
}
