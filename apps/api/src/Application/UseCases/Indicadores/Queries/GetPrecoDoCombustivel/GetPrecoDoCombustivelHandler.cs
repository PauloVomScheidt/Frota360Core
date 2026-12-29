using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Indicador.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Indicadores.Queries.GetPrecoDoCombustivel
{
    public sealed class GetPrecoDoCombustivelHandler(IAbastecimentoRepository abastecimentoRepository,
                                                     IEmpresaRepository empresaRepository,
                                                     ICurrentUserService currentUser)
        : IQueryHandler<GetPrecoDoCombustivelQuery, PrecoDoCombustivelResponse>
    {
        public async Task<PrecoDoCombustivelResponse> HandleAsync(GetPrecoDoCombustivelQuery query, CancellationToken cancellationToken = default)
        {
            var empresaId = currentUser.EmpresaId;
            var hoje = DateTime.Now.Date;
            var mes = MesDoIndicador.De(query.Filtro, hoje);
            var empresa = await empresaRepository.GetByIdAsync(empresaId)
                ?? throw new InvalidOperationException("Empresa não encontrada.");

            var postos = PrecoDoCombustivel.Medir(await abastecimentoRepository.SomarPorPostoAsync(empresaId, mes.Inicio, mes.Fim));
            var anteriores = PrecoDoCombustivel.Medir(
                await abastecimentoRepository.SomarPorPostoAsync(empresaId, mes.Anterior.Inicio, mes.Anterior.Fim));

            return new PrecoDoCombustivelResponse
            {
                Ano = mes.Inicio.Year,
                Mes = mes.Inicio.Month,
                Meta = empresa.Metas.PrecoDoCombustivel,
                ValorAMais = PrecoDoCombustivel.ValorAMais(postos),
                Percentual = PrecoDoCombustivel.Percentual(postos),
                PercentualMesAnterior = PrecoDoCombustivel.Percentual(anteriores),
                Postos =
                [
                    .. postos.OrderBy(p => p.Gasto.TipoCombustivelNome).ThenBy(p => p.PrecoMedio).ThenBy(p => p.Gasto.PostoNome)
                        .Select(p => new PrecoNoPostoResponse
                        {
                            TipoCombustivelId = p.Gasto.TipoCombustivelId,
                            TipoCombustivelNome = p.Gasto.TipoCombustivelNome,
                            PostoId = p.Gasto.PostoId,
                            PostoNome = p.Gasto.PostoNome,
                            Litros = p.Gasto.Litros,
                            Valor = p.Gasto.Valor,
                            PrecoMedio = Math.Round(p.PrecoMedio, 3, MidpointRounding.AwayFromZero),
                            ValorAMais = p.ValorAMais is decimal aMais ? Math.Round(aMais, 2, MidpointRounding.AwayFromZero) : null
                        })
                ]
            };
        }
    }
}
