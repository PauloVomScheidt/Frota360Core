using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Documento.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Documentos.Commands.UpdateDocumento
{
    public sealed class UpdateDocumentoHandler(IDocumentoRepository repository,
                                               ICurrentUserService currentUser,
                                               IAuditoriaService auditoria,
                                               ILogger<UpdateDocumentoHandler> logger)
        : ICommandHandler<UpdateDocumentoCommand, DocumentoResponse?>
    {
        public async Task<DocumentoResponse?> HandleAsync(UpdateDocumentoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciando(logger, command.Id);

                var documento = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (documento is null)
                {
                    LogInexistente(logger, command.Id);
                    return null;
                }

                var descricao = DescricaoDoDocumento.Exigir(documento.Tipo, command.Data.Descricao);
                var vencimento = command.Data.DataVencimento.Date;

                var alteracoes = new AlteracoesBuilder()
                    .Comparar("Vencimento", documento.DataVencimento, vencimento)
                    .Comparar("Descrição", documento.Descricao, descricao)
                    .Construir();

                documento.DataVencimento = vencimento;
                documento.Descricao = descricao;

                var atualizado = await repository.UpdateAsync(documento);

                LogAtualizado(logger, atualizado.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.Documento, AcoesAuditoria.Atualizou, atualizado.Id,
                    $"Atualizou o documento {atualizado.Identificar()}", alteracoes);

                return atualizado.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErro(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciando =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando atualização do documento Id {Id}");
        private static void LogIniciando(ILogger logger, int id) => _logIniciando(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de atualizar documento inexistente. Id {Id}");
        private static void LogInexistente(ILogger logger, int id) => _logInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logAtualizado =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Documento atualizado com sucesso. Id {Id}");
        private static void LogAtualizado(ILogger logger, int id) => _logAtualizado(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErro =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao atualizar documento Id {Id}");
        private static void LogErro(ILogger logger, Exception ex, int id) => _logErro(logger, id, ex);
    }
}
