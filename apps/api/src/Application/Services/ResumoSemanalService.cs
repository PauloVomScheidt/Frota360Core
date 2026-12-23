using Frota360.Application.Common;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Documentos;
using Frota360.Application.UseCases.Manutencoes;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.Services
{
    /// <summary>
    /// RN25. Roda fora de requisição, sem <c>ICurrentUserService</c>: a empresa vem da iteração, nunca de um token.
    /// </summary>
    public class ResumoSemanalService(IEmpresaRepository empresaRepository,
                                      IEnvioResumoSemanalRepository envioRepository,
                                      IManutencaoRepository manutencaoRepository,
                                      IDocumentoRepository documentoRepository,
                                      IEmailService emailService,
                                      FrontendSettings frontend,
                                      ILogger<ResumoSemanalService> logger) : IResumoSemanalService
    {
        public async Task EnviarPendentesAsync(DateTime semana, CancellationToken cancellationToken = default)
        {
            foreach (var empresa in await empresaRepository.ListarAtivasAsync())
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    await EnviarDaEmpresaAsync(empresa, semana, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    LogErroNaEmpresa(logger, empresa.Id, ex);
                }
            }
        }

        private async Task EnviarDaEmpresaAsync(Empresa empresa, DateTime semana, CancellationToken cancellationToken)
        {
            var destinatarios = await envioRepository.ListarDestinatariosAsync(empresa.Id, semana);
            if (destinatarios.Count == 0)
                return;

            var resumo = (await manutencaoRepository.ListarPendentesAsync(empresa.Id))
                .Select(m => m.ToResponse())
                .ToList()
                .Resumir();
            var documentos = await documentoRepository.ListarAsync(empresa.Id);
            var documentosAvisados = documentos.Resumir();
            var temPendencia = resumo.Atrasadas + resumo.Vencendo + documentosAvisados.Vencidos + documentosAvisados.Vencendo > 0;
            var enviados = 0;

            foreach (var usuario in destinatarios)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Sem pendência a semana também é reservada, senão a primeira que surgisse mais tarde dispararia o e-mail.
                if (!await envioRepository.ReservarAsync(usuario.Id, semana) || !temPendencia)
                    continue;

                try
                {
                    await emailService.EnviarAsync(usuario.Email, EmailDoResumoSemanal.Assunto(resumo, documentosAvisados),
                        EmailDoResumoSemanal.Corpo(usuario, empresa, resumo, documentos, frontend.BaseUrl));
                    enviados++;
                }
                catch (EmailRecusadoException ex)
                {
                    await envioRepository.LiberarAsync(usuario.Id, semana);
                    LogEnvioRecusado(logger, usuario.Id, ex);
                }
                catch (Exception ex)
                {
                    LogEnvioIncerto(logger, usuario.Id, ex);
                }
            }

            LogResumoDaEmpresa(logger, empresa.Id, enviados, resumo.Atrasadas, resumo.Vencendo);
        }

        private static readonly Action<ILogger, int, int, int, int, Exception?> _logResumoDaEmpresa =
            LoggerMessage.Define<int, int, int, int>(LogLevel.Information, default, "Resumo semanal da empresa {EmpresaId}: {Enviados} e-mail(s), {Atrasadas} atrasadas e {Vencendo} vencendo");
        private static void LogResumoDaEmpresa(ILogger logger, int empresaId, int enviados, int atrasadas, int vencendo) => _logResumoDaEmpresa(logger, empresaId, enviados, atrasadas, vencendo, null);

        private static readonly Action<ILogger, int, Exception?> _logEnvioRecusado =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Resumo semanal recusado pelo provedor para o usuário {UsuarioId}. Nova tentativa no próximo ciclo");
        private static void LogEnvioRecusado(ILogger logger, int usuarioId, Exception ex) => _logEnvioRecusado(logger, usuarioId, ex);

        private static readonly Action<ILogger, int, Exception?> _logEnvioIncerto =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Resumo semanal do usuário {UsuarioId} sem confirmação do provedor. Não será repetido nesta semana, para não chegar em dobro");
        private static void LogEnvioIncerto(ILogger logger, int usuarioId, Exception ex) => _logEnvioIncerto(logger, usuarioId, ex);

        private static readonly Action<ILogger, int, Exception?> _logErroNaEmpresa =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao enviar o resumo semanal da empresa {EmpresaId}");
        private static void LogErroNaEmpresa(ILogger logger, int empresaId, Exception ex) => _logErroNaEmpresa(logger, empresaId, ex);
    }
}
