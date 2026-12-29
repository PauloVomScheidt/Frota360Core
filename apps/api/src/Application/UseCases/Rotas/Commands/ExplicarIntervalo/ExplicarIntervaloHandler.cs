using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Rotas.Commands.ExplicarIntervalo
{
    public sealed class ExplicarIntervaloHandler(IRotaRepository repository,
                                                 IVeiculoRepository veiculoRepository,
                                                 ICurrentUserService currentUser,
                                                 IAuditoriaService auditoria,
                                                 ILogger<ExplicarIntervaloHandler> logger)
        : ICommandHandler<ExplicarIntervaloCommand, bool>
    {
        public async Task<bool> HandleAsync(ExplicarIntervaloCommand command, CancellationToken cancellationToken = default)
        {
            var empresaId = currentUser.EmpresaId;
            var rota = await repository.GetByIdAsync(command.RotaId, empresaId);

            if (rota is null)
                return false;

            var veiculo = await veiculoRepository.GetByIdAsync(rota.CodigoVeiculo, empresaId)
                ?? throw new InvalidOperationException($"Veículo {rota.CodigoVeiculo} não encontrado.");

            var intervalo = IntervalosSemRota
                .Calcular(await repository.ListarPontosAsync(empresaId, veiculo.Id), [veiculo])
                .FirstOrDefault(i => i.Seguinte?.Id == rota.Id)
                ?? throw new InvalidOperationException("Não há mais km sem rota para explicar neste intervalo. Atualize a lista.");

            rota.KmSemRotaExplicado = intervalo.Km;
            rota.ExplicacaoKmSemRota = command.Data.Explicacao.Trim();
            await repository.UpdateAsync(rota);

            LogExplicado(logger, intervalo.Km, rota.Id, null);

            await auditoria.RegistrarAsync(EntidadesAuditadas.Rota, AcoesAuditoria.Conferiu, rota.Id,
                $"Explicou {intervalo.Km} km sem rota do veículo {veiculo.Placa}, antes da rota #{rota.Id}: {rota.ExplicacaoKmSemRota}");

            return true;
        }

        private static readonly Action<ILogger, int, int, Exception?> LogExplicado =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "{Km} km sem rota explicados antes da rota {RotaId}");
    }
}
