using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Infrastructure.Data;
using Frota360.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Frota360.IntegrationTests
{
    [Collection(BancoCollection.Nome)]
    public class DocumentoRepositoryTests(BancoFixture fixture)
    {
        private static async Task<(int EmpresaId, int VeiculoId, int MotoristaId)> MontarAsync(Frota360DbContext contexto)
        {
            var empresa = new Empresa { Nome = Unicos.Texto("Empresa"), DataInclusao = DateTime.Now };
            contexto.Empresas.Add(empresa);
            await contexto.SaveChangesAsync();

            var veiculo = new Veiculo { EmpresaId = empresa.Id, NomeVeiculo = "Volvo FH", MarcaVeiculo = "Volvo", Placa = Unicos.Placa(), DataInclusao = DateTime.Now };
            var motorista = new Usuario
            {
                EmpresaId = empresa.Id, Nome = "Motorista", Email = Unicos.Email("doc"), SenhaHash = "x", Role = Roles.Motorista, DataInclusao = DateTime.Now
            };
            contexto.AddRange(veiculo, motorista);
            await contexto.SaveChangesAsync();
            return (empresa.Id, veiculo.Id, motorista.Id);
        }

        private static Documento Novo(int empresaId, TipoDocumento tipo, int? veiculoId, int? motoristaId, int ano = 2027) => new()
        {
            EmpresaId = empresaId, Tipo = tipo, VeiculoId = veiculoId, MotoristaId = motoristaId,
            DataVencimento = new DateTime(ano, 3, 31), DataInclusao = DateTime.Now
        };

        [Fact]
        public async Task Crud_DeveRespeitarAEmpresaEOrdenarPeloVencimento()
        {
            await using var contexto = fixture.CriarContexto();
            var (empresa, veiculo, motorista) = await MontarAsync(contexto);
            var repositorio = new DocumentoRepository(contexto);

            var cnh = await repositorio.AddAsync(Novo(empresa, TipoDocumento.Cnh, null, motorista, 2028));
            var licenciamento = await repositorio.AddAsync(Novo(empresa, TipoDocumento.Licenciamento, veiculo, null));
            contexto.ChangeTracker.Clear();

            var lista = await repositorio.ListarAsync(empresa);
            Assert.Equal([licenciamento.Id, cnh.Id], lista.Select(d => d.Id));
            Assert.NotNull(lista[0].Veiculo);
            Assert.NotNull(lista[1].Motorista);
            Assert.Empty(await repositorio.ListarAsync(empresa + 1_000_000));
            Assert.Null(await repositorio.GetByIdAsync(cnh.Id, empresa + 1_000_000));

            Assert.Equal(new DateTime(2028, 3, 31), await repositorio.GetValidadeDaCnhAsync(empresa, motorista));
            Assert.Null(await repositorio.GetValidadeDaCnhAsync(empresa, motorista + 1_000_000));
            Assert.True(await repositorio.ExisteComVeiculoAsync(empresa, veiculo));
            Assert.True(await repositorio.ExisteDoTipoAsync(empresa, TipoDocumento.Cnh, null, motorista));
            Assert.False(await repositorio.ExisteDoTipoAsync(empresa, TipoDocumento.Seguro, veiculo, null));

            var lido = (await repositorio.GetByIdAsync(licenciamento.Id, empresa))!;
            lido.DataVencimento = new DateTime(2029, 3, 31);
            await repositorio.UpdateAsync(lido);
            await repositorio.DeleteAsync((await repositorio.GetByIdAsync(cnh.Id, empresa))!);
            contexto.ChangeTracker.Clear();

            Assert.Equal(2029, Assert.Single(await repositorio.ListarAsync(empresa)).DataVencimento.Year);
        }

        [Fact]
        public async Task Banco_DeveRecusarCnhOuLicenciamentoRepetido_MasAceitarDoisSeguros()
        {
            await using var contexto = fixture.CriarContexto();
            var (empresa, veiculo, motorista) = await MontarAsync(contexto);

            contexto.Documentos.AddRange(
                Novo(empresa, TipoDocumento.Licenciamento, veiculo, null), Novo(empresa, TipoDocumento.Cnh, null, motorista),
                Novo(empresa, TipoDocumento.Seguro, veiculo, null), Novo(empresa, TipoDocumento.Seguro, veiculo, null));
            await contexto.SaveChangesAsync();

            await RecusaAsync(Novo(empresa, TipoDocumento.Licenciamento, veiculo, null));
            await RecusaAsync(Novo(empresa, TipoDocumento.Cnh, null, motorista));
        }

        [Fact]
        public async Task Banco_DeveExigirExatamenteUmDono()
        {
            await using var contexto = fixture.CriarContexto();
            var (empresa, veiculo, motorista) = await MontarAsync(contexto);

            await RecusaAsync(Novo(empresa, TipoDocumento.Outro, null, null));
            await RecusaAsync(Novo(empresa, TipoDocumento.Outro, veiculo, motorista));
        }

        private async Task RecusaAsync(Documento documento)
        {
            await using var contexto = fixture.CriarContexto();
            contexto.Documentos.Add(documento);
            await Assert.ThrowsAsync<DbUpdateException>(() => contexto.SaveChangesAsync());
        }
    }
}
