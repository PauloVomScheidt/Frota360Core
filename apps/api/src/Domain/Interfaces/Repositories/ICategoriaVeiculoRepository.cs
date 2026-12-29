using Frota360.Domain.Entities;

namespace Frota360.Domain.Interfaces.Repositories
{
    public interface ICategoriaVeiculoRepository
    {
        Task<IReadOnlyList<CategoriaVeiculo>> GetAllAsync(int empresaId, bool apenasAtivos = false);
        Task<CategoriaVeiculo?> GetByIdAsync(int id, int empresaId);
        Task<bool> ExisteNomeAsync(int empresaId, string nome, int? ignorarId = null);
        Task<CategoriaVeiculo> AddAsync(CategoriaVeiculo categoria);

        Task AddRangeAsync(IEnumerable<CategoriaVeiculo> categorias);

        Task<CategoriaVeiculo> UpdateAsync(CategoriaVeiculo categoria);
        Task DeleteAsync(CategoriaVeiculo categoria);
    }
}
