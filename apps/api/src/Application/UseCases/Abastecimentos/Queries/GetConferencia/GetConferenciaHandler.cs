using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Abastecimentos.Queries.GetConferencia
{
    public sealed class GetConferenciaHandler(IAbastecimentoRepository repository,
                                              IVeiculoRepository veiculoRepository,
                                              ICurrentUserService currentUser,
                                              ILogger<GetConferenciaHandler> logger)
        : IQueryHandler<GetConferenciaQuery, IReadOnlyList<string>>
    {
        private const int IdDoRascunho = 0;

        public async Task<IReadOnlyList<string>> HandleAsync(GetConferenciaQuery query, CancellationToken cancellationToken = default)
        {
            if (query.Litros <= 0 || query.Odometro <= 0
                || await veiculoRepository.GetByIdAsync(query.VeiculoId, currentUser.EmpresaId) is not { } veiculo)
                return [];

            var historico = await repository.ListarPontosAsync(currentUser.EmpresaId, [veiculo.Id]);
            var rascunho = new PontoDeAbastecimento(IdDoRascunho, veiculo.Id, query.Data, query.Odometro, query.Litros,
                veiculo.CapacidadeTanque, Conferido: false);

            var avisos = RegrasDeConsumo.Avaliar([.. historico.Where(p => p.Id != query.IgnorarId), rascunho])
                .GetValueOrDefault(IdDoRascunho, []);

            LogConferido(logger, veiculo.Id, avisos.Count, null);

            return avisos;
        }

        private static readonly Action<ILogger, int, int, Exception?> LogConferido =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Abastecimento do veículo {VeiculoId} conferido antes de salvar: {Quantidade} avisos");
    }
}
