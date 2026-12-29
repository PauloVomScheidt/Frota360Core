using Frota360.Domain.Common;
using Frota360.Domain.Entities;

namespace Frota360.Application.UseCases.Rotas
{
    /// <param name="Seguinte">Nula no trecho rodado depois da última rota.</param>
    public sealed record IntervaloSemRota(Veiculo Veiculo, PontoDeRota Anterior, PontoDeRota? Seguinte, int KmDe, int KmAte)
    {
        public int Km => KmAte - KmDe;

        /// <summary>A explicação vale para o km que foi explicado: se a conta mudar, volta a pedir conferência.</summary>
        public string? Explicacao => Seguinte?.KmSemRotaExplicado == Km ? Seguinte.ExplicacaoKmSemRota : null;
    }

    /// <summary>
    /// RN31: km que o odômetro andou sem rota registrada. É um pedido de conferência, não acusação:
    /// rota esquecida e número digitado errado produzem o mesmo sinal.
    /// </summary>
    public static class IntervalosSemRota
    {
        public const int ToleranciaKm = 10;

        public static IEnumerable<IntervaloSemRota> Calcular(IEnumerable<PontoDeRota> rotas, IEnumerable<Veiculo> veiculos)
        {
            var porVeiculo = rotas.ToLookup(r => r.VeiculoId);
            return veiculos.SelectMany(v => DoVeiculo(v, porVeiculo[v.Id]));
        }

        private static IEnumerable<IntervaloSemRota> DoVeiculo(Veiculo veiculo, IEnumerable<PontoDeRota> rotas)
        {
            // Pelo km, e não pela data: rota lançada com atraso entra fora da ordem do calendário.
            var porKm = rotas.OrderBy(r => r.KmInicial).ThenBy(r => r.DataInicio).ThenBy(r => r.Id).ToList();
            PontoDeRota? anterior = null;

            foreach (var rota in porKm)
            {
                if (anterior?.KmFinal is int fim && rota.KmInicial - fim > ToleranciaKm)
                    yield return new IntervaloSemRota(veiculo, anterior, rota, fim, rota.KmInicial);

                // Sem km final não se sabe até onde ela foi: o trecho seguinte fica sem conta.
                if (rota.KmFinal is null || anterior?.KmFinal is null || rota.KmFinal >= anterior.KmFinal)
                    anterior = rota;
            }

            if (veiculo.Ativo && anterior?.KmFinal is int ultimo && !porKm.Any(r => r.Aberta)
                && veiculo.Quilometragem - ultimo > ToleranciaKm)
                yield return new IntervaloSemRota(veiculo, anterior, null, ultimo, veiculo.Quilometragem);
        }
    }
}
