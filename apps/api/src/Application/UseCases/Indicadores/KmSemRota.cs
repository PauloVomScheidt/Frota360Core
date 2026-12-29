using Frota360.Application.UseCases.Rotas;
using Frota360.Domain.Common;

namespace Frota360.Application.UseCases.Indicadores
{
    /// <summary>RN34: km sem rota ainda não explicados ÷ (km das rotas + todos os km sem rota).</summary>
    public sealed record KmSemRota(int Intervalos, int KmSemExplicacao, int KmTotal)
    {
        public decimal? Percentual => Porcentagem.Calcular(KmSemExplicacao, KmTotal);

        /// <param name="hoje">O trecho depois da última rota não tem data: entra no mês corrente.</param>
        public static KmSemRota Medir(
            IEnumerable<PontoDeRota> rotas, IEnumerable<IntervaloSemRota> intervalos, MesDoIndicador mes, DateTime hoje)
        {
            var doMes = intervalos.Where(i => mes.Contem(i.Seguinte?.DataInicio ?? hoje)).ToList();
            var semExplicacao = doMes.Where(i => i.Explicacao is null).ToList();
            var kmDasRotas = rotas.Where(r => mes.Contem(r.DataFim)).Sum(r => Math.Max(0, (r.KmFinal ?? r.KmInicial) - r.KmInicial));

            return new KmSemRota(semExplicacao.Count, semExplicacao.Sum(i => i.Km), kmDasRotas + doMes.Sum(i => i.Km));
        }
    }
}
