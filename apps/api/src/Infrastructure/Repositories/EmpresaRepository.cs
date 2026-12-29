using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Frota360.Infrastructure.Repositories
{
    public class EmpresaRepository(Frota360DbContext context) : IEmpresaRepository
    {
        public async Task<Empresa> AddAsync(Empresa empresa)
        {
            context.Empresas.Add(empresa);
            await context.SaveChangesAsync();
            return empresa;
        }

        public async Task<bool> ExisteCnpjAsync(string cnpj)
            => await context.Empresas.AnyAsync(e => e.CNPJ == cnpj);

        public async Task<Empresa?> GetByIdAsync(int id)
            => await context.Empresas.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);

        public async Task<IReadOnlyList<Empresa>> ListarAtivasAsync()
            => await context.Empresas.AsNoTracking().Where(e => e.Ativo).OrderBy(e => e.Id).ToListAsync();

        public async Task AlterarMetasAsync(int id, MetasDosIndicadores metas)
            => await context.Empresas.Where(e => e.Id == id)
                .ExecuteUpdateAsync(e => e
                    .SetProperty(x => x.Metas.ManutencaoNoPrazo, metas.ManutencaoNoPrazo)
                    .SetProperty(x => x.Metas.KmSemRota, metas.KmSemRota)
                    .SetProperty(x => x.Metas.PrecoDoCombustivel, metas.PrecoDoCombustivel)
                    .SetProperty(x => x.Metas.UsoDaFrota, metas.UsoDaFrota)
                    .SetProperty(x => x.Metas.CustoPorKm, metas.CustoPorKm));
    }
}
