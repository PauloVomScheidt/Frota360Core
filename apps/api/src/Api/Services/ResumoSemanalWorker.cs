using Frota360.Application.Interfaces;

namespace Frota360.Api.Services
{
    /// <summary>
    /// Acorda a cada 15 minutos e, na segunda-feira a partir das 7h, envia o que faltar. Repetir é barato e seguro: a
    /// reserva por usuário e semana impede o envio em dobro, e o ciclo seguinte cobre um deploy ou uma queda às 7h.
    /// </summary>
    public sealed class ResumoSemanalWorker(IServiceScopeFactory escopos, ILogger<ResumoSemanalWorker> logger) : BackgroundService
    {
        private const int HoraDeInicio = 7;
        private static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(15);

        public static bool EhHoraDeEnviar(DateTime agora) => agora.DayOfWeek == DayOfWeek.Monday && agora.Hour >= HoraDeInicio;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var relogio = new PeriodicTimer(Intervalo);
            do
            {
                await VerificarAsync(DateTime.Now, stoppingToken);
            }
            while (await relogio.WaitForNextTickAsync(stoppingToken));
        }

        /// <summary>Exceção que escapasse de um BackgroundService derrubaria a API inteira.</summary>
        public async Task VerificarAsync(DateTime agora, CancellationToken cancellationToken)
        {
            if (!EhHoraDeEnviar(agora))
                return;

            try
            {
                using var escopo = escopos.CreateScope();
                await escopo.ServiceProvider.GetRequiredService<IResumoSemanalService>()
                    .EnviarPendentesAsync(agora.Date, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                LogErroNoCiclo(logger, ex);
            }
        }

        private static readonly Action<ILogger, Exception?> _logErroNoCiclo =
            LoggerMessage.Define(LogLevel.Error, default, "Erro no ciclo do resumo semanal. Nova tentativa em 15 minutos");
        private static void LogErroNoCiclo(ILogger logger, Exception ex) => _logErroNoCiclo(logger, ex);
    }

    public static class ResumoSemanalExtensions
    {
        /// <summary>Ligado só em Production, para um banco de desenvolvimento não mandar e-mail. <c>ResumoSemanal:Habilitado</c> decide no lugar do ambiente.</summary>
        public static IServiceCollection AddResumoSemanal(this IServiceCollection services, IConfiguration configuration, bool producao)
        {
            if (configuration.GetValue<bool?>("ResumoSemanal:Habilitado") ?? producao)
                services.AddHostedService<ResumoSemanalWorker>();
            return services;
        }
    }
}
