using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Interfaces;
using Frota360.Application.Services;
using Frota360.Application.UseCases.Importacoes;
using Microsoft.Extensions.DependencyInjection;
using FluentValidation;

namespace Frota360.Application.DependencyInjection
{
    public static class ApplicationExtensions
    {
        public static IServiceCollection AddApplication(this IServiceCollection services)
        {
            // Fluxos de autenticação/gestão permanecem como serviços (fora do CQRS)
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IConviteService, ConviteService>();
            services.AddScoped<IUsuarioService, UsuarioService>();
            services.AddScoped<IBackofficeService, BackofficeService>();
            services.AddScoped<IResumoSemanalService, ResumoSemanalService>();

            // Escrita da trilha de auditoria; a leitura é uma query CQRS
            services.AddScoped<IAuditoriaService, AuditoriaService>();

            // Infraestrutura CQRS manual
            services.AddScoped<IDispatcher, Dispatcher>();
            services.AddCqrsHandlers();
            services.AddScoped<AnalisadorDaImportacao>();

            services.AddValidatorsFromAssembly(typeof(ApplicationExtensions).Assembly);

            return services;
        }

        /// <summary>
        /// Varre a assembly da Application e registra todas as implementações de
        /// <see cref="IRequestHandler{TRequest,TResponse}"/> pelo seu contrato fechado,
        /// permitindo que o <see cref="Dispatcher"/> as resolva via DI.
        /// </summary>
        private static IServiceCollection AddCqrsHandlers(this IServiceCollection services)
        {
            var assembly = typeof(ApplicationExtensions).Assembly;

            var handlers = assembly.GetTypes()
                .Where(t => t is { IsAbstract: false, IsInterface: false })
                .SelectMany(t => t.GetInterfaces()
                    .Where(i => i.IsGenericType
                                && i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>))
                    .Select(i => new { Service = i, Implementation = t }));

            foreach (var handler in handlers)
                services.AddScoped(handler.Service, handler.Implementation);

            return services;
        }
    }
}
