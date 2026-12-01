using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.TipoDespesa.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposDespesa.Commands.CreateTipoDespesa
{
    public sealed partial class CreateTipoDespesaHandler(ITipoDespesaRepository repository,
                                                 ICurrentUserService currentUser,
                                                 IAuditoriaService auditoria,
                                                 ILogger<CreateTipoDespesaHandler> logger)
        : ICommandHandler<CreateTipoDespesaCommand, TipoDespesaResponse>
    {
        public async Task<TipoDespesaResponse> HandleAsync(CreateTipoDespesaCommand command, CancellationToken cancellationToken = default)
        {
            var request = command.Data;
            var nome = request.Nome.Trim();

            try
            {
                LogIniciandoCadastroDoTipoDeDespesa(logger, nome);

                // Checagem explícita para devolver mensagem legível em vez do erro do índice único.
                if (await repository.ExisteNomeAsync(currentUser.EmpresaId, nome))
                    throw new InvalidOperationException($"Já existe um tipo de despesa chamado \"{nome}\".");

                var criado = await repository.AddAsync(new TipoDespesa
                {
                    EmpresaId = currentUser.EmpresaId,
                    Nome = nome,
                    Ativo = true,
                    DataInclusao = DateTime.Now
                });

                LogTipoDeDespesaCadastradoComSucesso(logger, criado.Id, criado.Nome);

                await auditoria.RegistrarAsync(EntidadesAuditadas.TipoDespesa, AcoesAuditoria.Criou, criado.Id,
                    $"Criou o tipo de despesa \"{criado.Nome}\"");

                return criado.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoCadastrarTipoDeDespesa(logger, ex, nome);
                throw;
            }
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Iniciando cadastro do tipo de despesa {Nome}")]
        private static partial void LogIniciandoCadastroDoTipoDeDespesa(ILogger logger, string nome);

        [LoggerMessage(Level = LogLevel.Information, Message = "Tipo de despesa cadastrado com sucesso. Id {Id} | Nome {Nome}")]
        private static partial void LogTipoDeDespesaCadastradoComSucesso(ILogger logger, int id, string nome);

        [LoggerMessage(Level = LogLevel.Error, Message = "Erro ao cadastrar tipo de despesa {Nome}")]
        private static partial void LogErroAoCadastrarTipoDeDespesa(ILogger logger, Exception ex, string nome);
    }
}
