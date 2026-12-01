using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Abastecimento.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Abastecimentos.Queries.GetAbastecimentoById
{
    public sealed partial class GetAbastecimentoByIdHandler(IAbastecimentoRepository repository,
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

        [LoggerMessage(Level = LogLevel.Information, Message = "Buscando abastecimento Id {Id}")]
        private static partial void LogBuscandoAbastecimentoId(ILogger logger, int id);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Motorista {UsuarioId} tentou ler o abastecimento {Id}, que não é dele")]
        private static partial void LogMotoristaTentouLerOAbastecimentoQueNao(ILogger logger, int usuarioId, int id);
    }
}
