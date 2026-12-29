using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Frota360.Infrastructure.Repositories
{
    public class CategoriaVeiculoRepository(Frota360DbContext context) : ICategoriaVeiculoRepository
    {
        public async Task<IReadOnlyList<CategoriaVeiculo>> GetAllAsync(int empresaId, bool apenasAtivos = false)
            => await context.CategoriasVeiculo.AsNoTracking()
                .Where(c => c.EmpresaId == empresaId && (!apenasAtivos || c.Ativo))
                .OrderBy(c => c.Nome)
                .ToListAsync();

        public async Task<CategoriaVeiculo?> GetByIdAsync(int id, int empresaId)
            => await context.CategoriasVeiculo.FirstOrDefaultAsync(c => c.Id == id && c.EmpresaId == empresaId);

        public async Task<bool> ExisteNomeAsync(int empresaId, string nome, int? ignorarId = null)
            => await context.CategoriasVeiculo.AsNoTracking()
                .AnyAsync(c => c.EmpresaId == empresaId
                            && c.Nome == nome
                            && (ignorarId == null || c.Id != ignorarId));

        public async Task<CategoriaVeiculo> AddAsync(CategoriaVeiculo categoria)
        {
            context.CategoriasVeiculo.Add(categoria);
            await context.SaveChangesAsync();
            return categoria;
        }

        public async Task AddRangeAsync(IEnumerable<CategoriaVeiculo> categorias)
        {
            context.CategoriasVeiculo.AddRange(categorias);
            await context.SaveChangesAsync();
        }

        public async Task<CategoriaVeiculo> UpdateAsync(CategoriaVeiculo categoria)
        {
            context.CategoriasVeiculo.Update(categoria);
            await context.SaveChangesAsync();
            return categoria;
        }

        public async Task DeleteAsync(CategoriaVeiculo categoria)
        {
            context.CategoriasVeiculo.Remove(categoria);
            await context.SaveChangesAsync();
        }
    }
}
