using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Abastecimento.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Abastecimentos.Queries.GetAllAbastecimentos
{
    public sealed class GetAllAbastecimentosHandler(IAbastecimentoRepository repository,
                                                    ICurrentUserService currentUser,
                                                    ILogger<GetAllAbastecimentosHandler> logger)
        : IQueryHandler<GetAllAbastecimentosQuery, ResultadoPaginado<AbastecimentoResponse>>
    {
        public async Task<ResultadoPaginado<AbastecimentoResponse>> HandleAsync(
            GetAllAbastecimentosQuery query, CancellationToken cancellationToken = default)
        {
            var f = query.Filtro;

            LogBuscandoAbastecimentos(logger, f.Pagina, f.VeiculoId, f.MotoristaId, f.De, f.Ate);

            if (f.De is not null && f.Ate is not null && f.Ate < f.De)
                throw new InvalidOperationException("A data final do período não pode ser anterior à inicial.");

            var filtro = await FiltroDoUsuarioAsync(f, currentUser, repository);

            var (itens, total) = await repository.ConsultarAsync(currentUser.EmpresaId, filtro);

            LogForamEncontradosAbastecimentosNaPaginaNoTotal(logger, itens.Count, total);

            var avisos = currentUser.EhMotorista() || itens.Count == 0
                ? []
                : RegrasDeConsumo.Avaliar(await repository.ListarPontosAsync(
                    currentUser.EmpresaId, [.. itens.Select(a => a.VeiculoId).Distinct()]));

            return new ResultadoPaginado<AbastecimentoResponse>
            {
                Itens = itens.Select(a => a.ToResponse(avisos.GetValueOrDefault(a.Id))),
                Pagina = filtro.Pagina,
                TamanhoPagina = filtro.TamanhoPagina,
                Total = total
            };
        }

        /// <summary>
        /// Monta o filtro do repositório aplicando o segundo eixo.
        ///
        /// ⚠️ O recorte do motorista entra <b>no filtro</b>, e não depois da consulta: é o que faz
        /// o <c>COUNT</c> da paginação — e o total do rodapé, que sai do mesmo filtro — também
        /// sair recortado. Aplicado depois, o motorista veria o volume da empresa inteira.
        ///
        /// Compartilhado com o handler do resumo para que a listagem e o rodapé nunca divirjam.
        /// </summary>
        internal static async Task<FiltroAbastecimento> FiltroDoUsuarioAsync(
            DTOs.Abastecimento.Request.ConsultarAbastecimentosRequest f, ICurrentUserService currentUser,
            IAbastecimentoRepository repository)
            => new(
                f.Pagina,
                f.TamanhoPagina,
                f.VeiculoId,
                currentUser.EhMotorista() ? currentUser.UsuarioId : f.MotoristaId,
                f.De,
                f.Ate,
                f.AConferir && !currentUser.EhMotorista()
                    ? await IdsAConferirAsync(f.VeiculoId, currentUser.EmpresaId, repository)
                    : null);

        private static async Task<List<int>> IdsAConferirAsync(int? veiculoId, int empresaId, IAbastecimentoRepository repository)
        {
            var pontos = await repository.ListarPontosAsync(empresaId, veiculoId is int id ? [id] : null);
            var avisos = RegrasDeConsumo.Avaliar(pontos);

            return [.. pontos.Where(p => !p.Conferido && avisos.ContainsKey(p.Id)).Select(p => p.Id)];
        }

        private static readonly Action<ILogger, int, int?, int?, DateTime?, DateTime?, Exception?> _logBuscandoAbastecimentos =
            LoggerMessage.Define<int, int?, int?, DateTime?, DateTime?>(LogLevel.Information, default, "Buscando abastecimentos | Página {Pagina} | Veículo {VeiculoId} | Motorista {MotoristaId} | De {De} | Até {Ate}");
        private static void LogBuscandoAbastecimentos(ILogger logger, int pagina, int? veiculoId, int? motoristaId, DateTime? de, DateTime? ate) => _logBuscandoAbastecimentos(logger, pagina, veiculoId, motoristaId, de, ate, null);

        private static readonly Action<ILogger, int, int, Exception?> _logForamEncontradosAbastecimentosNaPaginaNoTotal =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Foram encontrados {Quantidade} abastecimentos na página, {Total} no total");
        private static void LogForamEncontradosAbastecimentosNaPaginaNoTotal(ILogger logger, int quantidade, int total) => _logForamEncontradosAbastecimentosNaPaginaNoTotal(logger, quantidade, total, null);
    }
}
