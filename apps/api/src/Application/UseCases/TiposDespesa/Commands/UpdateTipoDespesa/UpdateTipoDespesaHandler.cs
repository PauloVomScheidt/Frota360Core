using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.TipoDespesa.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposDespesa.Commands.UpdateTipoDespesa
{
    public sealed class UpdateTipoDespesaHandler(ITipoDespesaRepository repository,
                                                 ICurrentUserService currentUser,
                                                 IAuditoriaService auditoria,
                                                 ILogger<UpdateTipoDespesaHandler> logger)
        : ICommandHandler<UpdateTipoDespesaCommand, TipoDespesaResponse?>
    {
        public async Task<TipoDespesaResponse?> HandleAsync(UpdateTipoDespesaCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoAtualizacaoDoTipoDeDespesaId(logger, command.Id);

                var tipo = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (tipo is null)
                {
                    LogTentativaDeAtualizarTipoDeDespesaInexistente(logger, command.Id);
                    return null;
                }

                var request = command.Data;
                var nome = request.Nome.Trim();

                if (await repository.ExisteNomeAsync(currentUser.EmpresaId, nome, ignorarId: tipo.Id))
                    throw new InvalidOperationException($"Já existe um tipo de despesa chamado \"{nome}\".");

                var alteracoes = new AlteracoesBuilder()
                    .Comparar("Nome", tipo.Nome, nome)
                    .Comparar("Ativo", tipo.Ativo, request.Ativo)
                    .Comparar("Exige motorista", tipo.ExigeMotorista, request.ExigeMotorista)
                    .Construir();

                tipo.Nome = nome;
                tipo.Ativo = request.Ativo;
                tipo.ExigeMotorista = request.ExigeMotorista;

                var atualizado = await repository.UpdateAsync(tipo);

                LogTipoDeDespesaAtualizadoComSucesso(logger, atualizado.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.TipoDespesa, AcoesAuditoria.Atualizou, atualizado.Id,
                    $"Atualizou o tipo de despesa \"{atualizado.Nome}\"", alteracoes);

                return atualizado.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoAtualizarTipoDeDespesaId(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoAtualizacaoDoTipoDeDespesaId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando atualização do tipo de despesa Id {Id}");
        private static void LogIniciandoAtualizacaoDoTipoDeDespesaId(ILogger logger, int id) => _logIniciandoAtualizacaoDoTipoDeDespesaId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeAtualizarTipoDeDespesaInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de atualizar tipo de despesa inexistente. Id {Id}");
        private static void LogTentativaDeAtualizarTipoDeDespesaInexistente(ILogger logger, int id) => _logTentativaDeAtualizarTipoDeDespesaInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTipoDeDespesaAtualizadoComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Tipo de despesa atualizado com sucesso. Id {Id}");
        private static void LogTipoDeDespesaAtualizadoComSucesso(ILogger logger, int id) => _logTipoDeDespesaAtualizadoComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoAtualizarTipoDeDespesaId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao atualizar tipo de despesa Id {Id}");
        private static void LogErroAoAtualizarTipoDeDespesaId(ILogger logger, Exception ex, int id) => _logErroAoAtualizarTipoDeDespesaId(logger, id, ex);
    }
}
