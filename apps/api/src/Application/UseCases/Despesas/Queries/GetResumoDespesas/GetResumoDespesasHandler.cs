using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Despesa.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Despesas.Queries.GetAllDespesas;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Despesas.Queries.GetResumoDespesas
{
    public sealed partial class GetResumoDespesasHandler(IDespesaRepository repository,
                                                 ICurrentUserService currentUser,
                                                 ILogger<GetResumoDespesasHandler> logger)
        : IQueryHandler<GetResumoDespesasQuery, ResumoDespesasResponse>
    {
        public async Task<ResumoDespesasResponse> HandleAsync(
            GetResumoDespesasQuery query, CancellationToken cancellationToken = default)
        {
            var f = query.Filtro;

            LogResumindoDespesas(logger, f.VeiculoId, f.TipoDespesaId, f.De, f.Ate);

            if (f.De is not null && f.Ate is not null && f.Ate < f.De)
                throw new InvalidOperationException("A data final do período não pode ser anterior à inicial.");

            var resumo = await repository.ResumirAsync(currentUser.EmpresaId, GetAllDespesasHandler.Filtro(f));

            LogResumo(logger, resumo.Quantidade, resumo.ValorTotal);

            return new ResumoDespesasResponse
            {
                Quantidade = resumo.Quantidade,
                ValorTotal = resumo.ValorTotal
            };
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Resumindo despesas | Veículo {VeiculoId} | Tipo {TipoId} | De {De} | Até {Ate}")]
        private static partial void LogResumindoDespesas(ILogger logger, int? veiculoId, int? tipoId, DateTime? de, DateTime? ate);

        [LoggerMessage(Level = LogLevel.Information, Message = "Resumo: {Quantidade} despesas somando {ValorTotal}")]
        private static partial void LogResumo(ILogger logger, int quantidade, decimal valorTotal);
    }
}
