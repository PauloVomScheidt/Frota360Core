using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposManutencao.Commands.DeleteTipoManutencao
{
    public sealed class DeleteTipoManutencaoHandler(ITipoManutencaoRepository repository,
                                                    IManutencaoRepository manutencaoRepository,
                                                    ICurrentUserService currentUser,
                                                    IAuditoriaService auditoria,
                                                    ILogger<DeleteTipoManutencaoHandler> logger)
        : ICommandHandler<DeleteTipoManutencaoCommand, bool>
    {
        public async Task<bool> HandleAsync(DeleteTipoManutencaoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoRemocaoDoTipoDeManutencaoId(logger, command.Id);

                var tipo = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (tipo is null)
                {
                    LogTentativaDeRemoverTipoDeManutencaoInexistente(logger, command.Id);
                    return false;
                }

                // Tipo em uso não some: apagá-lo levaria junto o histórico do veículo.
                // Para tirá-lo de circulação sem perder o passado, basta marcá-lo como inativo.
                if (await manutencaoRepository.ExisteComTipoAsync(currentUser.EmpresaId, tipo.Id))
                    throw new InvalidOperationException(
                        $"O tipo \"{tipo.Nome}\" está em uso por manutenções e não pode ser excluído. Inative-o.");

                await repository.DeleteAsync(tipo);

                LogTipoDeManutencaoRemovidoComSucesso(logger, command.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.TipoManutencao, AcoesAuditoria.Excluiu, command.Id,
                    $"Excluiu o tipo de manutenção \"{tipo.Nome}\"");

                return true;
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoRemoverTipoDeManutencaoId(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoRemocaoDoTipoDeManutencaoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando remoção do tipo de manutenção Id {Id}");
        private static void LogIniciandoRemocaoDoTipoDeManutencaoId(ILogger logger, int id) => _logIniciandoRemocaoDoTipoDeManutencaoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeRemoverTipoDeManutencaoInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de remover tipo de manutenção inexistente. Id {Id}");
        private static void LogTentativaDeRemoverTipoDeManutencaoInexistente(ILogger logger, int id) => _logTentativaDeRemoverTipoDeManutencaoInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTipoDeManutencaoRemovidoComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Tipo de manutenção removido com sucesso. Id {Id}");
        private static void LogTipoDeManutencaoRemovidoComSucesso(ILogger logger, int id) => _logTipoDeManutencaoRemovidoComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoRemoverTipoDeManutencaoId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao remover tipo de manutenção Id {Id}");
        private static void LogErroAoRemoverTipoDeManutencaoId(ILogger logger, Exception ex, int id) => _logErroAoRemoverTipoDeManutencaoId(logger, id, ex);
    }
}
