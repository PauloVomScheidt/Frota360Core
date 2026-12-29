using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.CategoriasVeiculo.Commands.DeleteCategoriaVeiculo
{
    public sealed class DeleteCategoriaVeiculoHandler(ICategoriaVeiculoRepository repository,
                                                     IVeiculoRepository veiculoRepository,
                                                     ICurrentUserService currentUser,
                                                     IAuditoriaService auditoria,
                                                     ILogger<DeleteCategoriaVeiculoHandler> logger)
        : ICommandHandler<DeleteCategoriaVeiculoCommand, bool>
    {
        public async Task<bool> HandleAsync(DeleteCategoriaVeiculoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoRemocaoDaCategoriaDeVeiculoId(logger, command.Id);

                var categoria = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (categoria is null)
                {
                    LogTentativaDeRemoverCategoriaDeVeiculoInexistente(logger, command.Id);
                    return false;
                }

                if (await veiculoRepository.ExisteComCategoriaAsync(currentUser.EmpresaId, categoria.Id))
                    throw new InvalidOperationException(
                        $"A categoria \"{categoria.Nome}\" está em uso por veículos e não pode ser excluída. Inative-a.");

                await repository.DeleteAsync(categoria);

                LogCategoriaDeVeiculoRemovidaComSucesso(logger, command.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.CategoriaVeiculo, AcoesAuditoria.Excluiu, command.Id,
                    $"Excluiu a categoria de veículo \"{categoria.Nome}\"");

                return true;
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoRemoverCategoriaDeVeiculoId(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoRemocaoDaCategoriaDeVeiculoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando remoção da categoria de veículo Id {Id}");
        private static void LogIniciandoRemocaoDaCategoriaDeVeiculoId(ILogger logger, int id) => _logIniciandoRemocaoDaCategoriaDeVeiculoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeRemoverCategoriaDeVeiculoInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de remover categoria de veículo inexistente. Id {Id}");
        private static void LogTentativaDeRemoverCategoriaDeVeiculoInexistente(ILogger logger, int id) => _logTentativaDeRemoverCategoriaDeVeiculoInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logCategoriaDeVeiculoRemovidaComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Categoria de veículo removida com sucesso. Id {Id}");
        private static void LogCategoriaDeVeiculoRemovidaComSucesso(ILogger logger, int id) => _logCategoriaDeVeiculoRemovidaComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoRemoverCategoriaDeVeiculoId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao remover categoria de veículo Id {Id}");
        private static void LogErroAoRemoverCategoriaDeVeiculoId(ILogger logger, Exception ex, int id) => _logErroAoRemoverCategoriaDeVeiculoId(logger, id, ex);
    }
}
