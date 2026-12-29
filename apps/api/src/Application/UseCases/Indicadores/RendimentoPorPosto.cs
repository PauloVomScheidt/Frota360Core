using Frota360.Application.UseCases.Abastecimentos;
using Frota360.Domain.Common;
using Frota360.Domain.Enums;

namespace Frota360.Application.UseCases.Indicadores
{
    /// <param name="Diferenca">Em %, contra os mesmos veículos nos outros postos. Nulo com poucos registros.</param>
    public sealed record RendimentoNoPosto(int TipoCombustivelId, int PostoId, int Trechos, decimal? Diferenca)
    {
        public SituacaoDoRendimento Situacao => Diferenca switch
        {
            null => SituacaoDoRendimento.PoucosRegistros,
            >= RendimentoPorPosto.DiferencaRelevante => SituacaoDoRendimento.RendeMais,
            <= -RendimentoPorPosto.DiferencaRelevante => SituacaoDoRendimento.RendeMenos,
            _ => SituacaoDoRendimento.SemDiferenca
        };
    }

    /// <summary>
    /// RN40: quanto o combustível de cada posto rende. O trecho entre dois abastecimentos é do posto do
    /// primeiro, e cada veículo é comparado só com ele mesmo nos outros postos: o km/l puro apontaria como
    /// pior o posto que atende os veículos mais pesados.
    /// </summary>
    public static class RendimentoPorPosto
    {
        public const int Meses = 6;
        public const int MinimoDeTrechos = 10;
        public const decimal DiferencaRelevante = 5m;
        public const decimal ParteMinimaDoTanque = 0.5m;

        private sealed record Trecho(int VeiculoId, int TipoCombustivelId, int PostoId, int Km, decimal Litros);

        /// <param name="historico">Completo, e não só o do período: os avisos da RN29 dependem dele.</param>
        /// <param name="fim">Exclusivo.</param>
        public static IReadOnlyList<RendimentoNoPosto> Medir(IReadOnlyCollection<PontoDeAbastecimento> historico, DateTime de, DateTime fim)
        {
            var comAviso = RegrasDeConsumo.Avaliar(historico);

            return
            [
                .. historico.GroupBy(p => p.VeiculoId)
                    .SelectMany(doVeiculo => Trechos(doVeiculo, comAviso, de, fim))
                    .GroupBy(t => t.TipoCombustivelId)
                    .SelectMany(Comparar)
            ];
        }

        private static IEnumerable<Trecho> Trechos(IEnumerable<PontoDeAbastecimento> doVeiculo,
            Dictionary<int, IReadOnlyList<string>> comAviso, DateTime de, DateTime fim)
        {
            var porOdometro = doVeiculo.OrderBy(p => p.Odometro).ThenBy(p => p.Data).ThenBy(p => p.Id).ToList();

            return porOdometro.Zip(porOdometro.Skip(1))
                .Where(par => par.First.Data >= de && par.Second.Data < fim
                    && par.Second.Odometro > par.First.Odometro
                    && par.First.TipoCombustivelId == par.Second.TipoCombustivelId
                    && !comAviso.ContainsKey(par.First.Id) && !comAviso.ContainsKey(par.Second.Id)
                    && PredominaNoTanque(par.First))
                .Select(par => new Trecho(par.First.VeiculoId, par.First.TipoCombustivelId, par.First.PostoId,
                    par.Second.Odometro - par.First.Odometro, par.Second.Litros));
        }

        private static bool PredominaNoTanque(PontoDeAbastecimento ponto)
            => ponto.CapacidadeTanque is not int capacidade || ponto.Litros >= capacidade * ParteMinimaDoTanque;

        private static IEnumerable<RendimentoNoPosto> Comparar(IGrouping<int, Trecho> doCombustivel)
        {
            var porVeiculo = doCombustivel.ToLookup(t => t.VeiculoId);

            foreach (var doPosto in doCombustivel.GroupBy(t => t.PostoId))
            {
                var (comparaveis, km, kmEsperado) = (0, 0, 0m);

                foreach (var aqui in doPosto.GroupBy(t => t.VeiculoId))
                {
                    var foraDaqui = porVeiculo[aqui.Key].Where(t => t.PostoId != doPosto.Key).ToList();
                    if (foraDaqui.Count == 0)
                        continue;

                    // O lado com menos trechos limita a confiança: 20 aqui contra 1 fora valem 1.
                    comparaveis += Math.Min(aqui.Count(), foraDaqui.Count);
                    km += aqui.Sum(t => t.Km);
                    kmEsperado += aqui.Sum(t => t.Litros) * foraDaqui.Sum(t => t.Km) / foraDaqui.Sum(t => t.Litros);
                }

                yield return new RendimentoNoPosto(doCombustivel.Key, doPosto.Key, doPosto.Count(),
                    comparaveis >= MinimoDeTrechos ? Porcentagem.Calcular(km - kmEsperado, kmEsperado) : null);
            }
        }
    }
}
