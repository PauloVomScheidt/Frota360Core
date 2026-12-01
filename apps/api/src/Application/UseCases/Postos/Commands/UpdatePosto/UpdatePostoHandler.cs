using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Posto.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Postos.Commands.UpdatePosto
{
    public sealed class UpdatePostoHandler(IPostoRepository repository,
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

        private static readonly Action<ILogger, int, Exception?> _logIniciandoAtualizacaoDoPostoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando atualização do posto Id {Id}");
        private static void LogIniciandoAtualizacaoDoPostoId(ILogger logger, int id) => _logIniciandoAtualizacaoDoPostoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeAtualizarPostoInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de atualizar posto inexistente. Id {Id}");
        private static void LogTentativaDeAtualizarPostoInexistente(ILogger logger, int id) => _logTentativaDeAtualizarPostoInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logPostoAtualizadoComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Posto atualizado com sucesso. Id {Id}");
        private static void LogPostoAtualizadoComSucesso(ILogger logger, int id) => _logPostoAtualizadoComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoAtualizarPostoId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao atualizar posto Id {Id}");
        private static void LogErroAoAtualizarPostoId(ILogger logger, Exception ex, int id) => _logErroAoAtualizarPostoId(logger, id, ex);
    }
}
