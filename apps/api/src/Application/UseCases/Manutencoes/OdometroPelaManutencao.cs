using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Manutencoes
{
    public static class OdometroPelaManutencao
    {
        /// <summary>
        /// Só avança o odômetro, nunca retrocede: uma conclusão lançada com atraso não pode
        /// apagar uma quilometragem mais recente registrada por outro fluxo.
        /// </summary>
        /// <returns>
        /// A placa (para a descrição da auditoria) e o odômetro anterior quando ele avançou —
        /// nulo quando a quilometragem informada não superou o que já estava lá.
        /// </returns>
        public static async Task<(string Placa, int? OdometroAnterior)> AvancarAsync(
            IVeiculoRepository veiculoRepository, int empresaId, int veiculoId, int quilometragemRealizada)
        {
            var veiculo = await veiculoRepository.GetByIdAsync(veiculoId, empresaId);

            if (veiculo is null)
                return ($"#{veiculoId}", null);

            if (quilometragemRealizada <= veiculo.Quilometragem)
                return (veiculo.Placa, null);

            var anterior = veiculo.Quilometragem;
            veiculo.Quilometragem = quilometragemRealizada;
            await veiculoRepository.UpdateAsync(veiculo);

            return (veiculo.Placa, anterior);
        }
    }
}
