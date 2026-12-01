using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Despesa.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Despesas.Queries.GetDespesaById
{
    public sealed partial class GetDespesaByIdHandler(IDespesaRepository repository,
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

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando despesa Id {Id}")]
        private static partial void LogBuscandoDespesaId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Despesa não encontrada. Id {Id}")]
        private static partial void LogDespesaNaoEncontrada(ILogger logger, int id);
    }
}
