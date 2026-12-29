using Frota360.Domain.Entities;
using Frota360.Domain.ReadModels;

namespace Frota360.Domain.Interfaces.Repositories
{
    public interface IVeiculoRepository
    {
        Task<IReadOnlyList<Veiculo>> GetAllAsync(int empresaId);
        Task<Veiculo> AddAsync(Veiculo veiculo);
        Task<Veiculo?> GetByIdAsync(int id, int empresaId);
        /// <summary>Rastreados: o que mudar neles vai no próximo SaveChanges.</summary>
        Task<IReadOnlyList<Veiculo>> ListarPorIdsAsync(int empresaId, IReadOnlyCollection<int> ids);
        Task<Veiculo> UpdateAsync(Veiculo veiculo);
        Task DeleteAsync(Veiculo veiculo);

        /// <summary>
        /// A maior leitura de cada veículo até o fim do dia <paramref name="ate"/>, entre rotas, abastecimentos e
        /// manutenções. Veículo sem leitura até lá fica de fora: o odômetro não tem histórico próprio.
        /// </summary>
        Task<IReadOnlyDictionary<int, int>> ListarOdometrosAteAsync(int empresaId, DateTime ate);

        /// <summary>As leituras de rotas, abastecimentos e manutenções do veículo, mês a mês, do mais antigo ao mais recente.</summary>
        Task<IReadOnlyList<OdometroDoMes>> ListarOdometroPorMesAsync(int empresaId, int veiculoId);

        Task<bool> ExisteComCategoriaAsync(int empresaId, int categoriaId);
        Task<bool> ExistePlacaAsync(int empresaId, string placa, int? ignorarId = null);
    }
}
