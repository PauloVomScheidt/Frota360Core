using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Abastecimento.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Abastecimentos.Queries.GetAbastecimentoAnterior
{
    public sealed class GetAbastecimentoAnteriorHandler(IAbastecimentoRepository repository,
                                                        ICurrentUserService currentUser,
                                                        ILogger<GetAbastecimentoAnteriorHandler> logger)
        : IQueryHandler<GetAbastecimentoAnteriorQuery, AbastecimentoAnteriorResponse?>
    {
        public async Task<AbastecimentoAnteriorResponse?> HandleAsync(
            GetAbastecimentoAnteriorQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoAbastecimentoAnterior(logger, query.VeiculoId, query.Odometro);

            // Sem recorte por motorista: a referência é do veículo. O escopo de empresa continua
            // valendo, e a resposta só carrega data e odômetro (ver AbastecimentoAnteriorResponse).
            var anterior = await repository.GetAnteriorPorOdometroAsync(
                currentUser.EmpresaId, query.VeiculoId, query.Odometro, query.IgnorarId);

            if (anterior is null)
            {
                LogNenhumAbastecimentoAnteriorAbaixoDeKm(logger, query.Odometro);
                return null;
            }

            return new AbastecimentoAnteriorResponse
            {
                DataAbastecimento = anterior.DataAbastecimento,
                Odometro = anterior.Odometro
            };
        }

        private static readonly Action<ILogger, int, int, Exception?> _logBuscandoAbastecimentoAnterior =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Buscando abastecimento anterior | Veículo {VeiculoId} | Odômetro {Odometro}");
        private static void LogBuscandoAbastecimentoAnterior(ILogger logger, int veiculoId, int odometro) => _logBuscandoAbastecimentoAnterior(logger, veiculoId, odometro, null);

        private static readonly Action<ILogger, int, Exception?> _logNenhumAbastecimentoAnteriorAbaixoDeKm =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Nenhum abastecimento anterior abaixo de {Odometro} km");
        private static void LogNenhumAbastecimentoAnteriorAbaixoDeKm(ILogger logger, int odometro) => _logNenhumAbastecimentoAnteriorAbaixoDeKm(logger, odometro, null);
    }
}
