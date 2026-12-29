using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Frota360.Infrastructure.Repositories
{
    public class VeiculoRepository(Frota360DbContext context) : IVeiculoRepository
    {
        public async Task<IReadOnlyList<Veiculo>> GetAllAsync(int empresaId)
            => await context.Veiculos.AsNoTracking()
                .Include(v => v.Categoria)
                .Where(v => v.EmpresaId == empresaId)
                .ToListAsync();

        public async Task<Veiculo?> GetByIdAsync(int id, int empresaId)
            => await context.Veiculos.FirstOrDefaultAsync(v => v.Id == id && v.EmpresaId == empresaId);

        public async Task<IReadOnlyList<Veiculo>> ListarPorIdsAsync(int empresaId, IReadOnlyCollection<int> ids)
            => await context.Veiculos.Where(v => v.EmpresaId == empresaId && ids.Contains(v.Id)).ToListAsync();

        public async Task<Veiculo> AddAsync(Veiculo veiculo)
        {
            context.Veiculos.Add(veiculo);
            await context.SaveChangesAsync();
            return veiculo;
        }

        public async Task DeleteAsync(Veiculo veiculo)
        {
            context.Veiculos.Remove(veiculo);
            await context.SaveChangesAsync();
        }

        public async Task<Veiculo> UpdateAsync(Veiculo veiculo)
        {
            context.Veiculos.Update(veiculo);
            await context.SaveChangesAsync();
            return veiculo;
        }

        public async Task<IReadOnlyDictionary<int, int>> ListarOdometrosAteAsync(int empresaId, DateTime ate)
        {
            var fim = ate.Date.AddDays(1);
            var rotas = context.Rotas.AsNoTracking().Where(r => r.EmpresaId == empresaId);

            return await rotas.Where(r => r.DataInicio < fim).Select(r => new { VeiculoId = r.CodigoVeiculo, Km = r.KmInicial })
                .Concat(rotas.Where(r => r.DataFim < fim && r.KmFinal != null)
                    .Select(r => new { VeiculoId = r.CodigoVeiculo, Km = r.KmFinal!.Value }))
                .Concat(context.Abastecimentos.Where(a => a.EmpresaId == empresaId && a.DataAbastecimento < fim)
                    .Select(a => new { a.VeiculoId, Km = a.Odometro }))
                .Concat(context.Manutencoes.Where(m => m.EmpresaId == empresaId && m.DataRealizacao < fim && m.QuilometragemRealizada != null)
                    .Select(m => new { m.VeiculoId, Km = m.QuilometragemRealizada!.Value }))
                .GroupBy(l => l.VeiculoId)
                .Select(g => new { VeiculoId = g.Key, Km = g.Max(l => l.Km) })
                .ToDictionaryAsync(l => l.VeiculoId, l => l.Km);
        }

        public async Task<bool> ExisteComCategoriaAsync(int empresaId, int categoriaId)
            => await context.Veiculos.AnyAsync(v => v.EmpresaId == empresaId && v.CategoriaVeiculoId == categoriaId);

        public async Task<bool> ExistePlacaAsync(int empresaId, string placa, int? ignorarId = null)
            => await context.Veiculos.AnyAsync(v => v.EmpresaId == empresaId
                && v.Placa == placa
                && (ignorarId == null || v.Id != ignorarId));
    }
}
