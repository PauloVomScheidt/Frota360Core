using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.TipoManutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposManutencao.Commands.UpdateTipoManutencao
{
    public sealed class UpdateTipoManutencaoHandler(ITipoManutencaoRepository repository,
                                                    ICurrentUserService currentUser,
                                                    IAuditoriaService auditoria,
                                                    ILogger<UpdateTipoManutencaoHandler> logger)
        : ICommandHandler<UpdateTipoManutencaoCommand, TipoManutencaoResponse?>
    {
        public async Task<TipoManutencaoResponse?> HandleAsync(UpdateTipoManutencaoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoAtualizacaoDoTipoDeManutencaoId(logger, command.Id);

                var tipo = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (tipo is null)
                {
                    LogTentativaDeAtualizarTipoDeManutencaoInexistente(logger, command.Id);
                    return null;
                }

                var request = command.Data;
                var nome = request.Nome.Trim();

                if (await repository.ExisteNomeAsync(currentUser.EmpresaId, nome, ignorarId: tipo.Id))
                    throw new InvalidOperationException($"Já existe um tipo de manutenção chamado \"{nome}\".");

                var alteracoes = new AlteracoesBuilder()
                    .Comparar("Nome", tipo.Nome, nome)
                    .Comparar("Intervalo (km)", tipo.IntervaloKm, request.IntervaloKm)
                    .Comparar("Intervalo (meses)", tipo.IntervaloMeses, request.IntervaloMeses)
                    .Comparar("Ativo", tipo.Ativo, request.Ativo)
                    .Construir();

                tipo.Nome = nome;
                tipo.IntervaloKm = request.IntervaloKm;
                tipo.IntervaloMeses = request.IntervaloMeses;
                tipo.Ativo = request.Ativo;

                var atualizado = await repository.UpdateAsync(tipo);

                LogTipoDeManutencaoAtualizadoComSucesso(logger, atualizado.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.TipoManutencao, AcoesAuditoria.Atualizou, atualizado.Id,
                    $"Editou o tipo de manutenção \"{atualizado.Nome}\"", alteracoes);

                return atualizado.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoAtualizarTipoDeManutencaoId(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoAtualizacaoDoTipoDeManutencaoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando atualização do tipo de manutenção Id {Id}");
        private static void LogIniciandoAtualizacaoDoTipoDeManutencaoId(ILogger logger, int id) => _logIniciandoAtualizacaoDoTipoDeManutencaoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeAtualizarTipoDeManutencaoInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de atualizar tipo de manutenção inexistente. Id {Id}");
        private static void LogTentativaDeAtualizarTipoDeManutencaoInexistente(ILogger logger, int id) => _logTentativaDeAtualizarTipoDeManutencaoInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTipoDeManutencaoAtualizadoComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Tipo de manutenção atualizado com sucesso. Id {Id}");
        private static void LogTipoDeManutencaoAtualizadoComSucesso(ILogger logger, int id) => _logTipoDeManutencaoAtualizadoComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoAtualizarTipoDeManutencaoId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao atualizar tipo de manutenção Id {Id}");
        private static void LogErroAoAtualizarTipoDeManutencaoId(ILogger logger, Exception ex, int id) => _logErroAoAtualizarTipoDeManutencaoId(logger, id, ex);
    }
}
