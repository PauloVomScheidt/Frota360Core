using System.Threading.RateLimiting;
using Frota360.Domain.Common;
using Microsoft.AspNetCore.RateLimiting;

namespace Frota360.Api
{
    public static class LimiteDeRequisicoes
    {
        public const string Autenticacao = "auth";
        public const string Refresh = "refresh";
        public const string Importacao = "importacao";

        public const int PorMinutoNoGeral = 200;
        public const int PorMinutoNaAutenticacao = 10;
        public const int PorMinutoNoRefresh = 30;
        public const int PorMinutoNaImportacao = 10;

        public static IServiceCollection AddLimiteDeRequisicoes(this IServiceCollection services) =>
            services.AddRateLimiter(options =>
            {
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(
                    context => PorIp(context, PorMinutoNoGeral));
                options.AddPolicy(Autenticacao, context => PorIp(context, PorMinutoNaAutenticacao));
                options.AddPolicy(Refresh, context => PorIp(context, PorMinutoNoRefresh));
                options.AddPolicy(Importacao, context => PorIp(context, PorMinutoNaImportacao));
                options.OnRejected = ResponderLimiteExcedido;
            });

        private static RateLimitPartition<string> PorIp(HttpContext context, int limitePorMinuto) =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limitePorMinuto,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                });

        private static async ValueTask ResponderLimiteExcedido(OnRejectedContext context, CancellationToken cancellationToken)
        {
            context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

            await context.HttpContext.Response.WriteAsJsonAsync(
                ApiResponse<object>.Fail("Muitas requisições. Tente novamente em instantes."), cancellationToken);
        }
    }
}
