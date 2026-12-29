using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.CategoriaVeiculo.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.CategoriasVeiculo.Commands.UpdateCategoriaVeiculo
{
    public sealed class UpdateCategoriaVeiculoHandler(ICategoriaVeiculoRepository repository,
                                                 ICurrentUserService currentUser,
                                                 IAuditoriaService auditoria,
                                                 ILogger<UpdateCategoriaVeiculoHandler> logger)
        : ICommandHandler<UpdateCategoriaVeiculoCommand, CategoriaVeiculoResponse?>
    {
        public async Task<CategoriaVeiculoResponse?> HandleAsync(UpdateCategoriaVeiculoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoAtualizacaoDaCategoriaDeVeiculoId(logger, command.Id);

                var categoria = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (categoria is null)
                {
                    LogTentativaDeAtualizarCategoriaDeVeiculoInexistente(logger, command.Id);
                    return null;
                }

                var request = command.Data;
                var nome = request.Nome.Trim();

                if (await repository.ExisteNomeAsync(currentUser.EmpresaId, nome, ignorarId: categoria.Id))
                    throw new InvalidOperationException($"Já existe uma categoria de veículo chamada \"{nome}\".");

                var alteracoes = new AlteracoesBuilder()
                    .Comparar("Nome", categoria.Nome, nome)
                    .Comparar("Ativa", categoria.Ativo, request.Ativo)
                    .Construir();

                categoria.Nome = nome;
                categoria.Ativo = request.Ativo;

                var atualizada = await repository.UpdateAsync(categoria);

                LogCategoriaDeVeiculoAtualizadaComSucesso(logger, atualizada.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.CategoriaVeiculo, AcoesAuditoria.Atualizou, atualizada.Id,
                    $"Atualizou a categoria de veículo \"{atualizada.Nome}\"", alteracoes);

                return atualizada.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoAtualizarCategoriaDeVeiculoId(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoAtualizacaoDaCategoriaDeVeiculoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando atualização da categoria de veículo Id {Id}");
        private static void LogIniciandoAtualizacaoDaCategoriaDeVeiculoId(ILogger logger, int id) => _logIniciandoAtualizacaoDaCategoriaDeVeiculoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeAtualizarCategoriaDeVeiculoInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de atualizar categoria de veículo inexistente. Id {Id}");
        private static void LogTentativaDeAtualizarCategoriaDeVeiculoInexistente(ILogger logger, int id) => _logTentativaDeAtualizarCategoriaDeVeiculoInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logCategoriaDeVeiculoAtualizadaComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Categoria de veículo atualizada com sucesso. Id {Id}");
        private static void LogCategoriaDeVeiculoAtualizadaComSucesso(ILogger logger, int id) => _logCategoriaDeVeiculoAtualizadaComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoAtualizarCategoriaDeVeiculoId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao atualizar categoria de veículo Id {Id}");
        private static void LogErroAoAtualizarCategoriaDeVeiculoId(ILogger logger, Exception ex, int id) => _logErroAoAtualizarCategoriaDeVeiculoId(logger, id, ex);
    }
}
