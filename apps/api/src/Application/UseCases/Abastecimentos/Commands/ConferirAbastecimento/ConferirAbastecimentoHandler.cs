using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Abastecimentos.Commands.ConferirAbastecimento
{
    public sealed class ConferirAbastecimentoHandler(IAbastecimentoRepository repository,
                                                     ICurrentUserService currentUser,
                                                     IAuditoriaService auditoria,
                                                     ILogger<ConferirAbastecimentoHandler> logger)
        : ICommandHandler<ConferirAbastecimentoCommand, bool>
    {
        public async Task<bool> HandleAsync(ConferirAbastecimentoCommand command, CancellationToken cancellationToken = default)
        {
            var abastecimento = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

            if (abastecimento is null)
                return false;

            if (abastecimento.ConferidoEm is not null)
                return true;

            abastecimento.ConferidoEm = DateTime.Now;
            await repository.UpdateAsync(abastecimento);

            LogConferido(logger, command.Id, null);

            await auditoria.RegistrarAsync(EntidadesAuditadas.Abastecimento, AcoesAuditoria.Conferiu, command.Id,
                $"Conferiu os avisos do abastecimento #{command.Id} do veículo {abastecimento.Veiculo?.Placa}");

            return true;
        }

        private static readonly Action<ILogger, int, Exception?> LogConferido =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Abastecimento {Id} marcado como conferido");
    }
}
