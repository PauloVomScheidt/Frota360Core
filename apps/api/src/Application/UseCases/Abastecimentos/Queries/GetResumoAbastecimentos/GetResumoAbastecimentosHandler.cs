using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Abastecimento.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Abastecimentos.Queries.GetAllAbastecimentos;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Abastecimentos.Queries.GetResumoAbastecimentos
{
    public sealed class GetResumoAbastecimentosHandler(IAbastecimentoRepository repository,
                                                       ICurrentUserService currentUser,
                                                       ILogger<GetResumoAbastecimentosHandler> logger)
        : IQueryHandler<GetResumoAbastecimentosQuery, ResumoAbastecimentosResponse>
    {
        public async Task<ResumoAbastecimentosResponse> HandleAsync(
            GetResumoAbastecimentosQuery query, CancellationToken cancellationToken = default)
        {
            var f = query.Filtro;

            LogResumindoAbastecimentos(logger, f.VeiculoId, f.MotoristaId, f.De, f.Ate);

            if (f.De is not null && f.Ate is not null && f.Ate < f.De)
                throw new InvalidOperationException("A data final do período não pode ser anterior à inicial.");

            // ⚠️ O mesmo filtro da listagem, inclusive o recorte do motorista: sem ele o rodapé
            // entregaria ao motorista o total da empresa.
            var filtro = await GetAllAbastecimentosHandler.FiltroDoUsuarioAsync(f, currentUser, repository);

            var resumo = await repository.ResumirAsync(currentUser.EmpresaId, filtro);

            LogResumo(logger, resumo.Quantidade, resumo.ValorTotal);

            return new ResumoAbastecimentosResponse
            {
                Quantidade = resumo.Quantidade,
                ValorTotal = resumo.ValorTotal
            };
        }

        private static readonly Action<ILogger, int?, int?, DateTime?, DateTime?, Exception?> _logResumindoAbastecimentos =
            LoggerMessage.Define<int?, int?, DateTime?, DateTime?>(LogLevel.Information, default, "Resumindo abastecimentos | Veículo {VeiculoId} | Motorista {MotoristaId} | De {De} | Até {Ate}");
        private static void LogResumindoAbastecimentos(ILogger logger, int? veiculoId, int? motoristaId, DateTime? de, DateTime? ate) => _logResumindoAbastecimentos(logger, veiculoId, motoristaId, de, ate, null);

        private static readonly Action<ILogger, int, decimal, Exception?> _logResumo =
            LoggerMessage.Define<int, decimal>(LogLevel.Information, default, "Resumo: {Quantidade} lançamentos somando {ValorTotal}");
        private static void LogResumo(ILogger logger, int quantidade, decimal valorTotal) => _logResumo(logger, quantidade, valorTotal, null);
    }
}
