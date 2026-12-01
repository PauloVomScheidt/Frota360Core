using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Motorista.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Motoristas.Queries.GetAllMotoristas
{
    public sealed partial class GetAllMotoristasHandler(IUsuarioRepository repository, ICurrentUserService currentUser, ILogger<GetAllMotoristasHandler> logger)
        : IQueryHandler<GetAllMotoristasQuery, IEnumerable<MotoristaResponse>>
    {
        public async Task<IEnumerable<MotoristaResponse>> HandleAsync(GetAllMotoristasQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoTodosOsMotoristas(logger);

            var motoristas = await repository.GetMotoristasByEmpresaAsync(currentUser.EmpresaId);

            LogForamEncontradosMotoristas(logger, motoristas.Count);

            return motoristas.Select(m => m.ToMotoristaResponse());
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando todos os motoristas")]
        private static partial void LogBuscandoTodosOsMotoristas(ILogger logger);

        [LoggerMessage(Level = LogLevel.Information, Message = "Foram encontrados {QuantidadeMotoristas} motoristas")]
        private static partial void LogForamEncontradosMotoristas(ILogger logger, int quantidadeMotoristas);
    }
}
