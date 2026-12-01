using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Auditoria.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Auditoria.Queries.GetLogsAuditoria
{
    public sealed class GetLogsAuditoriaHandler(ILogAuditoriaRepository repository,
                                                ICurrentUserService currentUser,
                                                ILogger<GetLogsAuditoriaHandler> logger)
        : IQueryHandler<GetLogsAuditoriaQuery, ResultadoPaginado<LogAuditoriaResponse>>
    {
        public async Task<ResultadoPaginado<LogAuditoriaResponse>> HandleAsync(
            GetLogsAuditoriaQuery query, CancellationToken cancellationToken = default)
        {
            var f = query.Filtro;

            LogConsultandoAuditoria(logger, f.Pagina, f.Entidade, f.Acao, f.UsuarioId);

            var filtro = new FiltroLogAuditoria(
                f.Pagina, f.TamanhoPagina, f.Entidade, f.Acao, f.UsuarioId, f.De, f.Ate);

            var (itens, total) = await repository.ConsultarAsync(currentUser.EmpresaId, filtro);

            LogAuditoriaConsultada(logger, itens.Count, total);

            return new ResultadoPaginado<LogAuditoriaResponse>
            {
                Itens = itens.Select(l => l.ToResponse()),
                Pagina = f.Pagina,
                TamanhoPagina = f.TamanhoPagina,
                Total = total
            };
        }

        private static readonly Action<ILogger, int, string?, string?, int?, Exception?> _logConsultandoAuditoria =
            LoggerMessage.Define<int, string?, string?, int?>(LogLevel.Information, default, "Consultando auditoria | Página {Pagina} | Entidade {Entidade} | Ação {Acao} | Usuário {UsuarioId}");
        private static void LogConsultandoAuditoria(ILogger logger, int pagina, string? entidade, string? acao, int? usuarioId) => _logConsultandoAuditoria(logger, pagina, entidade, acao, usuarioId, null);

        private static readonly Action<ILogger, int, int, Exception?> _logAuditoriaConsultada =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Auditoria consultada. {Quantidade} registros na página, {Total} no total");
        private static void LogAuditoriaConsultada(ILogger logger, int quantidade, int total) => _logAuditoriaConsultada(logger, quantidade, total, null);
    }
}
