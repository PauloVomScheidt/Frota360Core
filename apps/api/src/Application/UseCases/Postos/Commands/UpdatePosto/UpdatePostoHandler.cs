using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Posto.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Postos.Commands.UpdatePosto
{
    public sealed partial class UpdatePostoHandler(IPostoRepository repository,
                                           ICurrentUserService currentUser,
                                           IAuditoriaService auditoria,
                                           ILogger<UpdatePostoHandler> logger)
        : ICommandHandler<UpdatePostoCommand, PostoResponse?>
    {
        public async Task<PostoResponse?> HandleAsync(UpdatePostoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoAtualizacaoDoPostoId(logger, command.Id);

                var posto = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (posto is null)
                {
                    LogTentativaDeAtualizarPostoInexistente(logger, command.Id);
                    return null;
                }

                var request = command.Data;
                var nome = request.Nome.Trim();
                var cnpj = string.IsNullOrWhiteSpace(request.Cnpj) ? null : request.Cnpj.Trim();
                var cidade = string.IsNullOrWhiteSpace(request.Cidade) ? null : request.Cidade.Trim();

                if (await repository.ExisteNomeAsync(currentUser.EmpresaId, nome, ignorarId: posto.Id))
                    throw new InvalidOperationException($"Já existe um posto chamado \"{nome}\".");

                var alteracoes = new AlteracoesBuilder()
                    .Comparar("Nome", posto.Nome, nome)
                    .Comparar("CNPJ", posto.Cnpj, cnpj)
                    .Comparar("Cidade", posto.Cidade, cidade)
                    .Comparar("Ativo", posto.Ativo, request.Ativo)
                    .Construir();

                posto.Nome = nome;
                posto.Cnpj = cnpj;
                posto.Cidade = cidade;
                posto.Ativo = request.Ativo;

                var atualizado = await repository.UpdateAsync(posto);

                LogPostoAtualizadoComSucesso(logger, atualizado.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.Posto, AcoesAuditoria.Atualizou, atualizado.Id,
                    $"Atualizou o posto \"{atualizado.Nome}\"", alteracoes);

                return atualizado.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoAtualizarPostoId(logger, ex, command.Id);
                throw;
            }
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Iniciando atualização do posto Id {Id}")]
        private static partial void LogIniciandoAtualizacaoDoPostoId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Tentativa de atualizar posto inexistente. Id {Id}")]
        private static partial void LogTentativaDeAtualizarPostoInexistente(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Information, Message = "Posto atualizado com sucesso. Id {Id}")]
        private static partial void LogPostoAtualizadoComSucesso(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Error, Message = "Erro ao atualizar posto Id {Id}")]
        private static partial void LogErroAoAtualizarPostoId(ILogger logger, Exception ex, int id);
    }
}
