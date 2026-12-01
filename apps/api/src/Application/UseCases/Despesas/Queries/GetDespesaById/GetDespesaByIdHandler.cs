using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Despesa.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Despesas.Queries.GetDespesaById
{
    public sealed class GetDespesaByIdHandler(IDespesaRepository repository,
                                              ICurrentUserService currentUser,
                                              ILogger<GetDespesaByIdHandler> logger)
        : IQueryHandler<GetDespesaByIdQuery, DespesaResponse?>
    {
        public async Task<DespesaResponse?> HandleAsync(GetDespesaByIdQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoDespesaId(logger, query.Id);

            var despesa = await repository.GetByIdAsync(query.Id, currentUser.EmpresaId);

            if (despesa is null)
            {
                LogDespesaNaoEncontrada(logger, query.Id);
                return null;
            }

            return despesa.ToResponse();
        }

        private static readonly Action<ILogger, int, Exception?> _logBuscandoDespesaId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Buscando despesa Id {Id}");
        private static void LogBuscandoDespesaId(ILogger logger, int id) => _logBuscandoDespesaId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logDespesaNaoEncontrada =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Despesa não encontrada. Id {Id}");
        private static void LogDespesaNaoEncontrada(ILogger logger, int id) => _logDespesaNaoEncontrada(logger, id, null);
    }
}
