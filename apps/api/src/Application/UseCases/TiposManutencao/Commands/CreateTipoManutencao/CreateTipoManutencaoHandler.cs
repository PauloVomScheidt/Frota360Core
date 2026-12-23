using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.TipoManutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.TiposManutencao.Commands.CreateTipoManutencao
{
    public sealed class CreateTipoManutencaoHandler(ITipoManutencaoRepository repository,
                                                    ICurrentUserService currentUser,
                                                    IAuditoriaService auditoria,
                                                    ILogger<CreateTipoManutencaoHandler> logger)
        : ICommandHandler<CreateTipoManutencaoCommand, TipoManutencaoResponse>
    {
        public async Task<TipoManutencaoResponse> HandleAsync(CreateTipoManutencaoCommand command, CancellationToken cancellationToken = default)
        {
            var request = command.Data;
            var nome = request.Nome.Trim();

            try
            {
                LogIniciandoCadastroDoTipoDeManutencao(logger, nome);

                // Checagem explícita para devolver mensagem legível em vez do erro do índice único.
                if (await repository.ExisteNomeAsync(currentUser.EmpresaId, nome))
                    throw new InvalidOperationException($"Já existe um tipo de manutenção chamado \"{nome}\".");

                var criado = await repository.AddAsync(new TipoManutencao
                {
                    EmpresaId = currentUser.EmpresaId,
                    Nome = nome,
                    IntervaloKm = request.IntervaloKm,
                    IntervaloMeses = request.IntervaloMeses,
                    Ativo = true,
                    DataInclusao = DateTime.Now
                });

                LogTipoDeManutencaoCadastradoComSucesso(logger, criado.Id, criado.Nome);

                var plural = criado.IntervaloMeses == 1 ? "mês" : "meses";
                var intervalo = (criado.IntervaloKm, criado.IntervaloMeses) switch
                {
                    (null, null) => "sem intervalo definido",
                    (int km, null) => $"a cada {km} km",
                    (null, int meses) => $"a cada {meses} {plural}",
                    (int km, int meses) => $"a cada {km} km ou {meses} {plural}"
                };
                await auditoria.RegistrarAsync(EntidadesAuditadas.TipoManutencao, AcoesAuditoria.Criou, criado.Id,
                    $"Criou o tipo de manutenção \"{criado.Nome}\" ({intervalo})");

                return criado.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoCadastrarTipoDeManutencao(logger, ex, nome);
                throw;
            }
        }

        private static readonly Action<ILogger, string, Exception?> _logIniciandoCadastroDoTipoDeManutencao =
            LoggerMessage.Define<string>(LogLevel.Information, default, "Iniciando cadastro do tipo de manutenção {Nome}");
        private static void LogIniciandoCadastroDoTipoDeManutencao(ILogger logger, string nome) => _logIniciandoCadastroDoTipoDeManutencao(logger, nome, null);

        private static readonly Action<ILogger, int, string, Exception?> _logTipoDeManutencaoCadastradoComSucesso =
            LoggerMessage.Define<int, string>(LogLevel.Information, default, "Tipo de manutenção cadastrado com sucesso. Id {Id} | Nome {Nome}");
        private static void LogTipoDeManutencaoCadastradoComSucesso(ILogger logger, int id, string nome) => _logTipoDeManutencaoCadastradoComSucesso(logger, id, nome, null);

        private static readonly Action<ILogger, string, Exception?> _logErroAoCadastrarTipoDeManutencao =
            LoggerMessage.Define<string>(LogLevel.Error, default, "Erro ao cadastrar tipo de manutenção {Nome}");
        private static void LogErroAoCadastrarTipoDeManutencao(ILogger logger, Exception ex, string nome) => _logErroAoCadastrarTipoDeManutencao(logger, nome, ex);
    }
}
