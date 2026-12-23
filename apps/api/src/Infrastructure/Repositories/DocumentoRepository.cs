using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Frota360.Infrastructure.Repositories
{
    public class DocumentoRepository(Frota360DbContext context) : IDocumentoRepository
    {
        public async Task<IReadOnlyList<Documento>> ListarAsync(int empresaId)
            => await ComIncludes().AsNoTracking()
                .Where(d => d.EmpresaId == empresaId)
                .OrderBy(d => d.DataVencimento)
                .ThenBy(d => d.Id)
                .ToListAsync();

        public async Task<Documento?> GetByIdAsync(int id, int empresaId)
            => await ComIncludes().FirstOrDefaultAsync(d => d.Id == id && d.EmpresaId == empresaId);

        public async Task<bool> ExisteComVeiculoAsync(int empresaId, int veiculoId)
            => await context.Documentos.AnyAsync(d => d.EmpresaId == empresaId && d.VeiculoId == veiculoId);

        public async Task<bool> ExisteDoTipoAsync(int empresaId, TipoDocumento tipo, int? veiculoId, int? motoristaId)
            => await context.Documentos.AnyAsync(d => d.EmpresaId == empresaId
                                                   && d.Tipo == tipo
                                                   && d.VeiculoId == veiculoId
                                                   && d.MotoristaId == motoristaId);

        public async Task<DateTime?> GetValidadeDaCnhAsync(int empresaId, int motoristaId)
            => await context.Documentos
                .Where(d => d.EmpresaId == empresaId && d.MotoristaId == motoristaId && d.Tipo == TipoDocumento.Cnh)
                .Select(d => (DateTime?)d.DataVencimento)
                .FirstOrDefaultAsync();

        public async Task<Documento> AddAsync(Documento documento)
        {
            context.Documentos.Add(documento);
            await context.SaveChangesAsync();
            return documento;
        }

        public async Task<Documento> UpdateAsync(Documento documento)
        {
            context.Documentos.Update(documento);
            await context.SaveChangesAsync();
            return documento;
        }

        public async Task DeleteAsync(Documento documento)
        {
            context.Documentos.Remove(documento);
            await context.SaveChangesAsync();
        }

        private IQueryable<Documento> ComIncludes()
            => context.Documentos
                .Include(d => d.Veiculo)
                .Include(d => d.Motorista);
    }
}
