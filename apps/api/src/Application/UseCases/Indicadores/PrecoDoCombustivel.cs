using Frota360.Domain.ReadModels;

namespace Frota360.Application.UseCases.Indicadores
{
    /// <param name="ValorAMais">Nulo quando o combustível só foi comprado neste posto.</param>
    public sealed record PrecoNoPosto(GastoPorPosto Gasto, decimal PrecoMedio, decimal? ValorAMais);

    /// <summary>
    /// RN35: quanto a empresa pagou acima do posto mais barato que ela mesma usou no mês, por combustível.
    /// Combustível comprado em um posto só fica fora da conta.
    /// </summary>
    public static class PrecoDoCombustivel
    {
        public static IReadOnlyList<PrecoNoPosto> Medir(IEnumerable<GastoPorPosto> gastos)
            =>
            [
                .. gastos.Where(g => g.Litros > 0)
                    .GroupBy(g => g.TipoCombustivelId)
                    .SelectMany(combustivel =>
                    {
                        var menor = combustivel.Min(Preco);
                        var comparavel = combustivel.Count() > 1;
                        return combustivel.Select(g => new PrecoNoPosto(g, Preco(g), comparavel ? g.Valor - g.Litros * menor : null));
                    })
            ];

        public static decimal ValorAMais(IEnumerable<PrecoNoPosto> postos)
            => Math.Round(postos.Sum(p => p.ValorAMais ?? 0), 2, MidpointRounding.AwayFromZero);

        public static decimal? Percentual(IReadOnlyCollection<PrecoNoPosto> postos)
        {
            var comparados = postos.Where(p => p.ValorAMais is not null).ToList();
            var aMais = comparados.Sum(p => p.ValorAMais!.Value);
            return Porcentagem.Calcular(aMais, comparados.Sum(p => p.Gasto.Valor) - aMais);
        }

        private static decimal Preco(GastoPorPosto gasto) => gasto.Valor / gasto.Litros;
    }
}
