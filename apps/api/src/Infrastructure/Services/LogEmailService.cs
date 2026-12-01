using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace Frota360.Infrastructure.Services
{
    /// <summary>
    /// Implementação de desenvolvimento: não envia nada, apenas loga o conteúdo
    /// (o link de convite/reset aparece no console). Usada quando Resend:ApiKey não está configurada.
    /// </summary>
    public class LogEmailService(ILogger<LogEmailService> logger) : IEmailService
    {
        public Task EnviarAsync(string para, string assunto, CorpoDeEmail corpo)
        {
            // A versão em texto, e não a HTML: é ela que deixa o link legível no console.
            LogEMAILDEVPara(logger, para, assunto, Environment.NewLine, corpo.Texto);
            return Task.CompletedTask;
        }

        private static readonly Action<ILogger, string, string, string, string, Exception?> _logEMAILDEVPara =
            LoggerMessage.Define<string, string, string, string>(LogLevel.Warning, default, "[EMAIL DEV] Para: {Para} | Assunto: {Assunto}{Quebra}{Corpo}");
        private static void LogEMAILDEVPara(ILogger logger, string para, string assunto, string quebra, string corpo) => _logEMAILDEVPara(logger, para, assunto, quebra, corpo, null);
    }
}
