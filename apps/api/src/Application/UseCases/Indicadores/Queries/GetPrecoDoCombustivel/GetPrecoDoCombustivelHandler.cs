using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Indicador.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Conferencia;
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

            var abastecimentos = await abastecimentoRepository.ListarPontosAsync(empresaId);
            var recorte = new RecorteDaConferencia(abastecimentos.Select(a => a.VeiculoId).ToHashSet(), mes.Inicio, mes.Fim, hoje);

            var inicioDoRendimento = mes.Inicio.AddMonths(1 - RendimentoPorPosto.Meses);
            var usados = await abastecimentoRepository.SomarPorPostoAsync(empresaId, inicioDoRendimento, mes.Fim);
            var rendimentos = RendimentoPorPosto.Medir(abastecimentos, inicioDoRendimento, mes.Fim)
                .ToDictionary(r => (r.TipoCombustivelId, r.PostoId));

            return new PrecoDoCombustivelResponse
            {
                Ano = mes.Inicio.Year,
                Mes = mes.Inicio.Month,
                Meta = empresa.Metas.PrecoDoCombustivel,
                ValorAMais = PrecoDoCombustivel.ValorAMais(postos),
                Percentual = PrecoDoCombustivel.Percentual(postos),
                PercentualMesAnterior = PrecoDoCombustivel.Percentual(anteriores),
                PontosAConferir = PontosAConferir.Reunir(
                    PontosAConferir.AbastecimentoNaoConferido(abastecimentos, recorte),
                    PontosAConferir.CombustivelEmUmPosto([.. postos.Where(p => p.ValorAMais is null).Select(p => p.Gasto.TipoCombustivelNome)])),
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
                ],
                Rendimento =
                [
                    .. usados.Select(u => (Uso: u, Medido: rendimentos.GetValueOrDefault((u.TipoCombustivelId, u.PostoId))
                            ?? new RendimentoNoPosto(u.TipoCombustivelId, u.PostoId, 0, null)))
                        .OrderBy(r => r.Uso.TipoCombustivelNome).ThenByDescending(r => r.Medido.Diferenca ?? decimal.MinValue).ThenBy(r => r.Uso.PostoNome)
                        .Select(r => new RendimentoNoPostoResponse
                        {
                            TipoCombustivelId = r.Uso.TipoCombustivelId,
                            TipoCombustivelNome = r.Uso.TipoCombustivelNome,
                            PostoId = r.Uso.PostoId,
                            PostoNome = r.Uso.PostoNome,
                            AbastecimentosMedidos = r.Medido.Trechos,
                            Diferenca = r.Medido.Diferenca,
                            Situacao = r.Medido.Situacao.ToString()
                        })
                ]
            };
        }
    }
}
