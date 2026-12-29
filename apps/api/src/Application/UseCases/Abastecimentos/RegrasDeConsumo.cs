using System.Globalization;
using Frota360.Domain.Common;

namespace Frota360.Application.UseCases.Abastecimentos
{
    /// <summary>
    /// RN29: o que merece ser conferido num abastecimento. São avisos, nunca bloqueio, e o texto pede
    /// para conferir sem acusar: tanque parcial e lançamento esquecido produzem os mesmos sinais.
    /// </summary>
    public static class RegrasDeConsumo
    {
        public const decimal FolgaDoTanque = 0.05m;
        public const int KmMaximoPorDia = 1_500;
        public const decimal ToleranciaDeConsumo = 0.30m;
        public const int TrechosNaMediana = 10;
        public const int MinimoDeTrechos = 5;

        /// <returns>Os avisos por id de abastecimento; quem não tem aviso não aparece.</returns>
        public static Dictionary<int, IReadOnlyList<string>> Avaliar(IEnumerable<PontoDeAbastecimento> pontos)
        {
            var avisos = new Dictionary<int, IReadOnlyList<string>>();

            foreach (var doVeiculo in pontos.GroupBy(p => p.VeiculoId))
                AvaliarVeiculo([.. doVeiculo.OrderBy(p => p.Odometro).ThenBy(p => p.Data).ThenBy(p => p.Id)], avisos);

            return avisos;
        }

        private static void AvaliarVeiculo(List<PontoDeAbastecimento> porOdometro, Dictionary<int, IReadOnlyList<string>> avisos)
        {
            var dias = porOdometro
                .GroupBy(p => p.Data.Date)
                .OrderBy(g => g.Key)
                .Select(g => (Data: g.Key, Menor: g.Min(p => p.Odometro), Maior: g.Max(p => p.Odometro)))
                .ToList();
            var posicaoDoDia = dias.Select((d, i) => (d.Data, i)).ToDictionary(d => d.Data, d => d.i);
            var trechos = new List<decimal>();

            for (var i = 0; i < porOdometro.Count; i++)
            {
                var ponto = porOdometro[i];
                var anterior = i > 0 ? porOdometro[i - 1] : null;
                var consumo = anterior is not null && ponto.Odometro > anterior.Odometro
                    ? (ponto.Odometro - anterior.Odometro) / ponto.Litros
                    : (decimal?)null;

                // Odômetro errado já distorce o salto e o consumo: um aviso só, o da causa.
                string?[] encontrados =
                [
                    LitrosAcimaDoTanque(ponto),
                    ForaDeOrdem(ponto, dias, posicaoDoDia[ponto.Data.Date])
                        ?? Salto(ponto, anterior)
                        ?? ForaDoPadrao(consumo, trechos)
                ];

                if (encontrados.OfType<string>().ToList() is { Count: > 0 } doPonto)
                    avisos[ponto.Id] = doPonto;

                if (consumo is decimal medido)
                    trechos.Add(medido);
            }
        }

        private static string? LitrosAcimaDoTanque(PontoDeAbastecimento ponto)
            => ponto.CapacidadeTanque is int capacidade && ponto.Litros > capacidade * (1 + FolgaDoTanque)
                ? $"{Decimal(ponto.Litros, "0.###")} L não cabem no tanque de {Milhar(capacidade)} L. Confira os litros e a capacidade cadastrada no veículo."
                : null;

        /// <summary>Só os dias vizinhos: contra o histórico inteiro, um único erro marcaria todos os lançamentos seguintes.</summary>
        private static string? ForaDeOrdem(PontoDeAbastecimento ponto, List<(DateTime Data, int Menor, int Maior)> dias, int posicao)
        {
            if (posicao > 0 && dias[posicao - 1] is var antes && antes.Maior > ponto.Odometro)
                return $"O odômetro é menor que os {Milhar(antes.Maior)} km do abastecimento de {Dia(antes.Data)}. Confira o odômetro e a data.";

            if (posicao < dias.Count - 1 && dias[posicao + 1] is var depois && depois.Menor < ponto.Odometro)
                return $"O odômetro é maior que os {Milhar(depois.Menor)} km do abastecimento de {Dia(depois.Data)}. Confira o odômetro e a data.";

            return null;
        }

        private static string? Salto(PontoDeAbastecimento ponto, PontoDeAbastecimento? anterior)
        {
            if (anterior is null)
                return null;

            var dias = Math.Max(1, (ponto.Data.Date - anterior.Data.Date).Days);
            var km = ponto.Odometro - anterior.Odometro;

            return km > (long)KmMaximoPorDia * dias
                ? $"O odômetro avançou {Milhar(km)} km desde o abastecimento de {Dia(anterior.Data)}. Confira se o número foi digitado certo."
                : null;
        }

        private static string? ForaDoPadrao(decimal? consumo, List<decimal> trechos)
        {
            if (consumo is not decimal medido || trechos.Count < MinimoDeTrechos)
                return null;

            var habitual = Mediana([.. trechos.TakeLast(TrechosNaMediana).Order()]);

            if (Math.Abs(medido - habitual) <= habitual * ToleranciaDeConsumo)
                return null;

            return $"Consumo de {Decimal(medido, "0.0")} km/l, {(medido < habitual ? "abaixo" : "acima")} dos {Decimal(habitual, "0.0")} km/l habituais do veículo. "
                 + "Confira os litros e o odômetro. Se o tanque não foi enchido, pode estar certo.";
        }

        private static decimal Mediana(List<decimal> ordenados)
        {
            var meio = ordenados.Count / 2;
            return ordenados.Count % 2 == 1 ? ordenados[meio] : (ordenados[meio - 1] + ordenados[meio]) / 2;
        }

        private static string Milhar(int valor) => valor.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.');
        private static string Decimal(decimal valor, string formato) => valor.ToString(formato, CultureInfo.InvariantCulture).Replace('.', ',');
        private static string Dia(DateTime data) => data.ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture);
    }
}
