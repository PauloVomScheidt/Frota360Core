using Frota360.Domain.Entities;

namespace Frota360.Application.UseCases.Veiculos
{
    public static class RegrasDeVeiculo
    {
        public const int AnoMinimo = 1950;

        /// <summary>
        /// RN23: veículo inativo não recebe rota, abastecimento nem manutenção nova. A despesa
        /// fica de fora de propósito: multa e IPVA chegam depois de o carro sair da frota.
        /// </summary>
        public static void ExigirAtivo(Veiculo veiculo)
        {
            if (!veiculo.Ativo)
                throw new InvalidOperationException($"O veículo {veiculo.Placa} está inativo. Reative-o antes de continuar.");
        }
    }
}
