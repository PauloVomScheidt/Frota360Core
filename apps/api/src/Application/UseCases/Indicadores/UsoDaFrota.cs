using Frota360.Domain.Common;
using Frota360.Domain.Entities;

namespace Frota360.Application.UseCases.Indicadores
{
    public sealed record UsoDoVeiculo(Veiculo Veiculo, int DiasComRota, int DiasUteis)
    {
        public decimal? Percentual => Porcentagem.Calcular(DiasComRota, DiasUteis);
    }

    /// <summary>
    /// RN36: dias com rota ÷ dias de segunda a sexta, por veículo ativo. O dia de hoje fica fora, porque
    /// ainda não terminou, e feriado conta como dia útil.
    /// </summary>
    public static class UsoDaFrota
    {
        public static IReadOnlyList<UsoDoVeiculo> Medir(
            IEnumerable<PontoDeRota> rotas, IEnumerable<Veiculo> veiculos, MesDoIndicador mes, DateTime hoje)
        {
            var porVeiculo = rotas.ToLookup(r => r.VeiculoId);
            var fim = mes.Fim < hoje.Date ? mes.Fim : hoje.Date;

            return
            [
                .. veiculos.Where(v => v.Ativo)
                    .Select(v => DoVeiculo(v, porVeiculo[v.Id].ToList(), mes.Inicio, fim))
                    .Where(u => u.DiasUteis > 0)
            ];
        }

        public static decimal? Percentual(IReadOnlyCollection<UsoDoVeiculo> usos)
            => Porcentagem.Calcular(usos.Sum(u => u.DiasComRota), usos.Sum(u => u.DiasUteis));

        private static UsoDoVeiculo DoVeiculo(Veiculo veiculo, List<PontoDeRota> rotas, DateTime inicio, DateTime fim)
        {
            // A empresa pode ter lançado rotas anteriores ao cadastro do veículo.
            var desde = rotas.Select(r => r.DataInicio.Date).Append(veiculo.DataInclusao.Date).Min();
            var uteis = DiasUteis(desde > inicio ? desde : inicio, fim).ToHashSet();

            // Rota aberta conta só o dia da abertura: esquecida, ela pareceria uso todos os dias.
            var comRota = rotas
                .Where(r => r.DataInicio < fim && (r.DataFim ?? r.DataInicio) >= inicio)
                .SelectMany(r => DiasUteis(
                    r.DataInicio.Date > inicio ? r.DataInicio.Date : inicio,
                    (r.DataFim ?? r.DataInicio).Date.AddDays(1) < fim ? (r.DataFim ?? r.DataInicio).Date.AddDays(1) : fim))
                .Where(uteis.Contains)
                .Distinct()
                .Count();

            return new UsoDoVeiculo(veiculo, comRota, uteis.Count);
        }

        private static IEnumerable<DateTime> DiasUteis(DateTime de, DateTime ate)
        {
            for (var dia = de; dia < ate; dia = dia.AddDays(1))
                if (dia.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                    yield return dia;
        }
    }
}
