using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.TipoCombustivel.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposCombustivel.Commands.UpdateTipoCombustivel
{
    public sealed partial class UpdateTipoCombustivelHandler(ITipoCombustivelRepository repository,
                                                 ICurrentUserService currentUser,
                                                 IAuditoriaService auditoria,
                                                 ILogger<UpdateTipoCombustivelHandler> logger)
        : ICommandHandler<UpdateTipoCombustivelCommand, TipoCombustivelResponse?>
    {
        public async Task<TipoCombustivelResponse?> HandleAsync(UpdateTipoCombustivelCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoAtualizacaoDoTipoDeCombustivelId(logger, command.Id);

                var tipo = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (tipo is null)
                {
                    LogTentativaDeAtualizarTipoDeCombustivelInexistente(logger, command.Id);
                    return null;
                }

                var request = command.Data;
                var nome = request.Nome.Trim();

                if (await repository.ExisteNomeAsync(currentUser.EmpresaId, nome, ignorarId: tipo.Id))
                    throw new InvalidOperationException($"Já existe um tipo de combustível chamado \"{nome}\".");

                var alteracoes = new AlteracoesBuilder()
                    .Comparar("Nome", tipo.Nome, nome)
                    .Comparar("Ativo", tipo.Ativo, request.Ativo)
                    .Construir();

                tipo.Nome = nome;
                tipo.Ativo = request.Ativo;

                var atualizado = await repository.UpdateAsync(tipo);

                LogTipoDeCombustivelAtualizadoComSucesso(logger, atualizado.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.TipoCombustivel, AcoesAuditoria.Atualizou, atualizado.Id,
                    $"Atualizou o tipo de combustível \"{atualizado.Nome}\"", alteracoes);

                return atualizado.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoAtualizarTipoDeCombustivelId(logger, ex, command.Id);
                throw;
            }
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Iniciando atualização do tipo de combustível Id {Id}")]
        private static partial void LogIniciandoAtualizacaoDoTipoDeCombustivelId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Tentativa de atualizar tipo de combustível inexistente. Id {Id}")]
        private static partial void LogTentativaDeAtualizarTipoDeCombustivelInexistente(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Information, Message = "Tipo de combustível atualizado com sucesso. Id {Id}")]
        private static partial void LogTipoDeCombustivelAtualizadoComSucesso(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Error, Message = "Erro ao atualizar tipo de combustível Id {Id}")]
        private static partial void LogErroAoAtualizarTipoDeCombustivelId(ILogger logger, Exception ex, int id);
    }
}
