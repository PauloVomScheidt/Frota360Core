using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Postos.Commands.DeletePosto
{
    public sealed class DeletePostoHandler(IPostoRepository repository,
                                           IAbastecimentoRepository abastecimentoRepository,
                                           ICurrentUserService currentUser,
                                           IAuditoriaService auditoria,
                                           ILogger<DeletePostoHandler> logger)
        : ICommandHandler<DeletePostoCommand, bool>
    {
        public async Task<bool> HandleAsync(DeletePostoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoRemocaoDoPostoId(logger, command.Id);

                var posto = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (posto is null)
                {
                    LogTentativaDeRemoverPostoInexistente(logger, command.Id);
                    return false;
                }

                // Posto em uso não some: apagá-lo levaria junto o histórico de abastecimento.
                // Descredenciar é inativar — o passado continua nomeado.
                if (await abastecimentoRepository.ExisteComPostoAsync(currentUser.EmpresaId, posto.Id))
                    throw new InvalidOperationException(
                        $"O posto \"{posto.Nome}\" está em uso por abastecimentos e não pode ser excluído. Inative-o.");

                await repository.DeleteAsync(posto);

                LogPostoRemovidoComSucesso(logger, command.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.Posto, AcoesAuditoria.Excluiu, command.Id,
                    $"Excluiu o posto \"{posto.Nome}\"");

                return true;
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoRemoverPostoId(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoRemocaoDoPostoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando remoção do posto Id {Id}");
        private static void LogIniciandoRemocaoDoPostoId(ILogger logger, int id) => _logIniciandoRemocaoDoPostoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeRemoverPostoInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de remover posto inexistente. Id {Id}");
        private static void LogTentativaDeRemoverPostoInexistente(ILogger logger, int id) => _logTentativaDeRemoverPostoInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logPostoRemovidoComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Posto removido com sucesso. Id {Id}");
        private static void LogPostoRemovidoComSucesso(ILogger logger, int id) => _logPostoRemovidoComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoRemoverPostoId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao remover posto Id {Id}");
        private static void LogErroAoRemoverPostoId(ILogger logger, Exception ex, int id) => _logErroAoRemoverPostoId(logger, id, ex);
    }
}
