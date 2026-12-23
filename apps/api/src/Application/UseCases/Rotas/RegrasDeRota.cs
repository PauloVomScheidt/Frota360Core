using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Rotas
{
    public static class RegrasDeRota
    {
        /// <summary>
        /// RN22: um veículo e um motorista têm no máximo uma rota aberta. Na edição,
        /// <paramref name="ignorarRotaId"/> é a própria rota.
        /// </summary>
        public static async Task ExigirVeiculoEMotoristaLivresAsync(
            IRotaRepository repository, int empresaId, int veiculoId, int motoristaId, int? ignorarRotaId = null)
        {
            if (await repository.ExisteRotaAtivaComVeiculoAsync(empresaId, veiculoId, ignorarRotaId))
                throw new InvalidOperationException("Este veículo já está em rota. Encerre a rota aberta antes de iniciar outra.");

            var rotaDoMotorista = await repository.GetRotaAbertaDoMotoristaAsync(empresaId, motoristaId);

            if (rotaDoMotorista is not null && rotaDoMotorista.Id != ignorarRotaId)
                throw new InvalidOperationException("Este motorista já tem uma rota aberta. Encerre-a antes de iniciar outra.");
        }
    }
}
