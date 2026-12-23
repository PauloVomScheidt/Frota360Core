using Frota360.Domain.Entities;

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
        Task<bool> ExistePlacaAsync(int empresaId, string placa, int? ignorarId = null);
    }
}
