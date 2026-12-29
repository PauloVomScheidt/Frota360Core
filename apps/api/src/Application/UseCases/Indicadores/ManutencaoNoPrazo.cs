using Frota360.Domain.Entities;
using Frota360.Domain.Enums;

namespace Frota360.Application.UseCases.Indicadores
{
    public sealed record ManutencaoMedida(Manutencao Manutencao, SituacaoNoPrazo Situacao, int? Quilometragem);

    /// <summary>
    /// RN32: feitas até o km e a data previstos ÷ (feitas no mês + atrasadas no fim dele).
    /// Sem as atrasadas na conta, deixar de fazer a manutenção melhoraria o número.
    /// </summary>
    public static class ManutencaoNoPrazo
    {
        /// <param name="ate">Último dia medido, inclusive: o fim do mês ou, no mês corrente, hoje.</param>
        /// <param name="odometros">Quilometragem de cada veículo em <paramref name="ate"/>.</param>
        public static IReadOnlyList<ManutencaoMedida> Medir(
            IEnumerable<Manutencao> manutencoes, DateTime de, DateTime ate, IReadOnlyDictionary<int, int> odometros)
        {
            var fim = ate.Date.AddDays(1);
            var medidas = new List<ManutencaoMedida>();

            foreach (var m in manutencoes.Where(m => m.QuilometragemPrevista is not null || m.DataPrevista is not null))
            {
                if (m.Status == StatusManutencao.Realizada && m.DataRealizacao >= de && m.DataRealizacao < fim)
                    medidas.Add(new(m, FeitaNoPrazo(m) ? SituacaoNoPrazo.NoPrazo : SituacaoNoPrazo.ForaDoPrazo, m.QuilometragemRealizada));
                else if (EstavaPendente(m, fim))
                {
                    int? km = odometros.TryGetValue(m.VeiculoId, out var lido) ? lido : null;
                    if (km >= m.QuilometragemPrevista || m.DataPrevista?.Date <= ate.Date)
                        medidas.Add(new(m, SituacaoNoPrazo.Atrasada, km));
                }
            }

            return medidas;
        }

        public static decimal? Percentual(IReadOnlyCollection<ManutencaoMedida> medidas)
            => Porcentagem.Calcular(medidas.Count(m => m.Situacao == SituacaoNoPrazo.NoPrazo), medidas.Count);

        private static bool FeitaNoPrazo(Manutencao m)
            => !(m.QuilometragemRealizada > m.QuilometragemPrevista) && !(m.DataRealizacao?.Date > m.DataPrevista?.Date);

        private static bool EstavaPendente(Manutencao m, DateTime fim)
            => m.DataInclusao < fim && m.Status switch
            {
                StatusManutencao.Pendente => m.Veiculo?.Ativo == true,
                StatusManutencao.Realizada => m.DataRealizacao >= fim,
                _ => false
            };
    }
}
