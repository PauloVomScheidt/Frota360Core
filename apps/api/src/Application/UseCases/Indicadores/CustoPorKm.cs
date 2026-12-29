using Frota360.Domain.Entities;
using Frota360.Domain.ReadModels;

namespace Frota360.Application.UseCases.Indicadores
{
    /// <param name="MediaDaCategoria">Nula quando não há outro veículo da categoria para comparar.</param>
    public sealed record CustoPorKmDoVeiculo(Veiculo Veiculo, decimal Custo, int Km, decimal? MediaDaCategoria)
    {
        public decimal Valor => Custo / Km;

        public decimal? Diferenca => MediaDaCategoria is decimal media ? Porcentagem.Calcular(Valor - media, media) : null;
    }

    /// <summary>
    /// RN37: R$/km de cada veículo ativo contra a média da categoria dele, em três meses. A média é o custo
    /// somado ÷ o km somado, com o próprio veículo, e precisa de pelo menos dois.
    /// </summary>
    public static class CustoPorKm
    {
        public const int Meses = 3;

        public static IReadOnlyList<CustoPorKmDoVeiculo> Medir(
            IEnumerable<Veiculo> veiculos, IEnumerable<TotalCustoPorVeiculo> custos, IEnumerable<KmPorVeiculo> kms)
        {
            var custoDoVeiculo = custos.GroupBy(c => c.VeiculoId).ToDictionary(g => g.Key, g => g.Sum(c => c.Total));
            var kmDoVeiculo = kms.ToDictionary(k => k.VeiculoId, k => k.Km);

            return
            [
                .. veiculos
                    .Where(v => v.Ativo && v.CategoriaVeiculoId is not null)
                    .Select(v => (Veiculo: v, Custo: custoDoVeiculo.GetValueOrDefault(v.Id), Km: kmDoVeiculo.GetValueOrDefault(v.Id)))
                    .Where(x => x.Custo > 0 && x.Km > 0)
                    .GroupBy(x => x.Veiculo.CategoriaVeiculoId)
                    .SelectMany(categoria =>
                    {
                        decimal? media = categoria.Count() > 1 ? categoria.Sum(x => x.Custo) / categoria.Sum(x => x.Km) : null;
                        return categoria.Select(x => new CustoPorKmDoVeiculo(x.Veiculo, x.Custo, x.Km, media));
                    })
            ];
        }

        public static int? Acima(IReadOnlyCollection<CustoPorKmDoVeiculo> medidas, int meta)
            => medidas.Any(m => m.Diferenca is not null) ? medidas.Count(m => m.Diferenca > meta) : null;
    }
}
