using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Motorista.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Motoristas.Queries.GetAllMotoristas
{
    public sealed class GetAllMotoristasHandler(IUsuarioRepository repository, ICurrentUserService currentUser, ILogger<GetAllMotoristasHandler> logger)
        : IQueryHandler<GetAllMotoristasQuery, IEnumerable<MotoristaResponse>>
    {
        public async Task<IEnumerable<MotoristaResponse>> HandleAsync(GetAllMotoristasQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoTodosOsMotoristas(logger);

            var motoristas = await repository.GetMotoristasByEmpresaAsync(currentUser.EmpresaId);

            LogForamEncontradosMotoristas(logger, motoristas.Count);

            return motoristas.Select(m => m.ToMotoristaResponse());
        }

        private static readonly Action<ILogger, Exception?> _logBuscandoTodosOsMotoristas =
            LoggerMessage.Define(LogLevel.Information, default, "Buscando todos os motoristas");
        private static void LogBuscandoTodosOsMotoristas(ILogger logger) => _logBuscandoTodosOsMotoristas(logger, null);

        private static readonly Action<ILogger, int, Exception?> _logForamEncontradosMotoristas =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Foram encontrados {QuantidadeMotoristas} motoristas");
        private static void LogForamEncontradosMotoristas(ILogger logger, int quantidadeMotoristas) => _logForamEncontradosMotoristas(logger, quantidadeMotoristas, null);
    }
}
