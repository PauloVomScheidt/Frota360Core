using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Abastecimento.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Abastecimentos.Queries.GetAbastecimentoById
{
    public sealed class GetAbastecimentoByIdHandler(IAbastecimentoRepository repository,
                                                    ICurrentUserService currentUser,
                                                    ILogger<GetAbastecimentoByIdHandler> logger)
        : IQueryHandler<GetAbastecimentoByIdQuery, AbastecimentoResponse?>
    {
        public async Task<AbastecimentoResponse?> HandleAsync(GetAbastecimentoByIdQuery query, CancellationToken cancellationToken = default)
        {
            LogBuscandoAbastecimentoId(logger, query.Id);

            var abastecimento = await repository.GetByIdAsync(query.Id, currentUser.EmpresaId);

            if (abastecimento is null)
                return null;

            // Lançamento de outro motorista "não existe" para ele — 404, não 403, igual à
            // rota alheia.
            if (currentUser.EhMotorista() && abastecimento.MotoristaId != currentUser.UsuarioId)
            {
                LogMotoristaTentouLerOAbastecimentoQueNao(logger, currentUser.UsuarioId, query.Id);
                return null;
            }

            return abastecimento.ToResponse();
        }

        private static readonly Action<ILogger, int, Exception?> _logBuscandoAbastecimentoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Buscando abastecimento Id {Id}");
        private static void LogBuscandoAbastecimentoId(ILogger logger, int id) => _logBuscandoAbastecimentoId(logger, id, null);

        private static readonly Action<ILogger, int, int, Exception?> _logMotoristaTentouLerOAbastecimentoQueNao =
            LoggerMessage.Define<int, int>(LogLevel.Warning, default, "Motorista {UsuarioId} tentou ler o abastecimento {Id}, que não é dele");
        private static void LogMotoristaTentouLerOAbastecimentoQueNao(ILogger logger, int usuarioId, int id) => _logMotoristaTentouLerOAbastecimentoQueNao(logger, usuarioId, id, null);
    }
}
