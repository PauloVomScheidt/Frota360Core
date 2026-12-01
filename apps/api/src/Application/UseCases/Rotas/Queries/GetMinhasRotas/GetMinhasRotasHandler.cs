using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Rota.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Rotas.Queries.GetMinhasRotas
{
    /// <summary>
    /// Rotas do motorista logado. Escopo duplo — empresa (como todo o resto) e o próprio usuário,
    /// ambos vindos do token. O motorista é o usuário: não há id de motorista separado a resolver.
    ///
    /// A tela faz duas consultas com este mesmo handler: <c>ativo=true&amp;tamanhoPagina=1</c> para
    /// a rota em andamento e <c>ativo=false</c> paginado para o histórico. Antes ela baixava tudo
    /// e separava no cliente.
    /// </summary>
    public sealed class GetMinhasRotasHandler(IRotaRepository repository, ICurrentUserService currentUser, ILogger<GetMinhasRotasHandler> logger)
        : IQueryHandler<GetMinhasRotasQuery, ResultadoPaginado<RotaResponse>>
    {
        public async Task<ResultadoPaginado<RotaResponse>> HandleAsync(
            GetMinhasRotasQuery query, CancellationToken cancellationToken = default)
        {
            var f = query.Filtro;
            var motoristaId = currentUser.UsuarioId;

            LogBuscandoAsRotasDoMotorista(logger, motoristaId, f.Pagina, f.Ativo);

            var (itens, total) = await repository.ConsultarDoMotoristaAsync(
                currentUser.EmpresaId, motoristaId, new FiltroRota(f.Pagina, f.TamanhoPagina, f.Ativo));

            LogForamEncontradasRotasDoMotoristaNoTotal(logger, itens.Count, motoristaId, total);

            return new ResultadoPaginado<RotaResponse>
            {
                Itens = itens.Select(r => r.ToResponse()),
                Pagina = f.Pagina,
                TamanhoPagina = f.TamanhoPagina,
                Total = total
            };
        }

        private static readonly Action<ILogger, int, int, bool?, Exception?> _logBuscandoAsRotasDoMotorista =
            LoggerMessage.Define<int, int, bool?>(LogLevel.Information, default, "Buscando as rotas do motorista {MotoristaId} | Página {Pagina} | Ativo {Ativo}");
        private static void LogBuscandoAsRotasDoMotorista(ILogger logger, int motoristaId, int pagina, bool? ativo) => _logBuscandoAsRotasDoMotorista(logger, motoristaId, pagina, ativo, null);

        private static readonly Action<ILogger, int, int, int, Exception?> _logForamEncontradasRotasDoMotoristaNoTotal =
            LoggerMessage.Define<int, int, int>(LogLevel.Information, default, "Foram encontradas {Quantidade} rotas do motorista {MotoristaId}, {Total} no total");
        private static void LogForamEncontradasRotasDoMotoristaNoTotal(ILogger logger, int quantidade, int motoristaId, int total) => _logForamEncontradasRotasDoMotoristaNoTotal(logger, quantidade, motoristaId, total, null);
    }
}
