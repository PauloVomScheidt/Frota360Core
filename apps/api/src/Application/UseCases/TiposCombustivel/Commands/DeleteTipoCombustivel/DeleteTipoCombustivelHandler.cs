using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposCombustivel.Commands.DeleteTipoCombustivel
{
    public sealed partial class DeleteTipoCombustivelHandler(ITipoCombustivelRepository repository,
                                                     IAbastecimentoRepository abastecimentoRepository,
                                                     ICurrentUserService currentUser,
                                                     IAuditoriaService auditoria,
                                                     ILogger<DeleteTipoCombustivelHandler> logger)
        : ICommandHandler<DeleteTipoCombustivelCommand, bool>
    {
        public async Task<bool> HandleAsync(DeleteTipoCombustivelCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoRemocaoDoTipoDeCombustivelId(logger, command.Id);

                var tipo = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (tipo is null)
                {
                    LogTentativaDeRemoverTipoDeCombustivelInexistente(logger, command.Id);
                    return false;
                }

                // Tipo em uso não some: apagá-lo levaria junto o histórico de abastecimento.
                // Para tirá-lo de circulação sem perder o passado, basta marcá-lo como inativo.
                if (await abastecimentoRepository.ExisteComTipoCombustivelAsync(currentUser.EmpresaId, tipo.Id))
                    throw new InvalidOperationException(
                        $"O combustível \"{tipo.Nome}\" está em uso por abastecimentos e não pode ser excluído. Inative-o.");

                await repository.DeleteAsync(tipo);

                LogTipoDeCombustivelRemovidoComSucesso(logger, command.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.TipoCombustivel, AcoesAuditoria.Excluiu, command.Id,
                    $"Excluiu o tipo de combustível \"{tipo.Nome}\"");

                return true;
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoRemoverTipoDeCombustivelId(logger, ex, command.Id);
                throw;
            }
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Iniciando remoção do tipo de combustível Id {Id}")]
        private static partial void LogIniciandoRemocaoDoTipoDeCombustivelId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Tentativa de remover tipo de combustível inexistente. Id {Id}")]
        private static partial void LogTentativaDeRemoverTipoDeCombustivelInexistente(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Information, Message = "Tipo de combustível removido com sucesso. Id {Id}")]
        private static partial void LogTipoDeCombustivelRemovidoComSucesso(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Error, Message = "Erro ao remover tipo de combustível Id {Id}")]
        private static partial void LogErroAoRemoverTipoDeCombustivelId(ILogger logger, Exception ex, int id);
    }
}
