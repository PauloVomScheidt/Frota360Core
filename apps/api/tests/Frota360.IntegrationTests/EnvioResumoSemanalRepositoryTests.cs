using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Infrastructure.Data;
using Frota360.Infrastructure.Repositories;

namespace Frota360.IntegrationTests
{
    [Collection(BancoCollection.Nome)]
    public class EnvioResumoSemanalRepositoryTests(BancoFixture fixture)
    {
        private static readonly DateTime Semana = new(2026, 12, 28);

        private static async Task<(int EmpresaId, Dictionary<string, int> Ids)> MontarAsync(Frota360DbContext contexto)
        {
            var empresa = new Empresa { Nome = Unicos.Texto("Empresa"), DataInclusao = DateTime.Now };
            contexto.Empresas.Add(empresa);
            await contexto.SaveChangesAsync();

            Usuario Novo(string nome, string role, bool ativo = true, bool recebe = true) => new()
            {
                EmpresaId = empresa.Id, Nome = nome, Email = Unicos.Email("resumo"), SenhaHash = "x",
                Role = role, Ativo = ativo, RecebeResumoSemanal = recebe, DataInclusao = DateTime.Now
            };
            Usuario[] usuarios =
            [
                Novo("admin", Roles.Admin), Novo("supervisor", Roles.Supervisor), Novo("operador", Roles.Operador),
                Novo("motorista", Roles.Motorista), Novo("inativo", Roles.Admin, ativo: false), Novo("desligou", Roles.Admin, recebe: false)
            ];
            contexto.Usuarios.AddRange(usuarios);
            await contexto.SaveChangesAsync();
            return (empresa.Id, usuarios.ToDictionary(u => u.Nome, u => u.Id));
        }

        [Fact]
        public async Task ListarDestinatarios_SoAdminESupervisorAtivosQueNaoDesligaram()
        {
            await using var contexto = fixture.CriarContexto();
            var (empresaId, _) = await MontarAsync(contexto);
            await MontarAsync(contexto);
            await using var limpo = fixture.CriarContexto();

            var nomes = (await new EnvioResumoSemanalRepository(limpo).ListarDestinatariosAsync(empresaId, Semana)).Select(u => u.Nome);

            Assert.Equal(["admin", "supervisor"], nomes);
        }

        [Fact]
        public async Task Reservar_DeveValerUmaVezPorSemana_AteSerLiberada()
        {
            await using var contexto = fixture.CriarContexto();
            var (empresaId, ids) = await MontarAsync(contexto);
            var repositorio = new EnvioResumoSemanalRepository(contexto);
            var admin = ids["admin"];

            Assert.True(await repositorio.ReservarAsync(admin, Semana));
            Assert.False(await repositorio.ReservarAsync(admin, Semana));
            Assert.True(await repositorio.ReservarAsync(admin, Semana.AddDays(7)));
            Assert.DoesNotContain(await repositorio.ListarDestinatariosAsync(empresaId, Semana), u => u.Id == admin);

            await repositorio.LiberarAsync(admin, Semana);

            Assert.Contains(await repositorio.ListarDestinatariosAsync(empresaId, Semana), u => u.Id == admin);
            Assert.DoesNotContain(await repositorio.ListarDestinatariosAsync(empresaId, Semana.AddDays(7)), u => u.Id == admin);
        }

        [Fact]
        public async Task ReservasSimultaneas_SoUmaDeveVencer()
        {
            await using var contexto = fixture.CriarContexto();
            var (_, ids) = await MontarAsync(contexto);

            var resultados = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
            {
                await using var proprio = fixture.CriarContexto();
                return await new EnvioResumoSemanalRepository(proprio).ReservarAsync(ids["admin"], Semana);
            }));

            Assert.Single(resultados, r => r);
        }

        [Fact]
        public async Task ListarAtivas_NaoDeveTrazerEmpresaInativa()
        {
            await using var contexto = fixture.CriarContexto();
            var ativa = new Empresa { Nome = Unicos.Texto("Ativa"), DataInclusao = DateTime.Now };
            var inativa = new Empresa { Nome = Unicos.Texto("Inativa"), Ativo = false, DataInclusao = DateTime.Now };
            contexto.Empresas.AddRange(ativa, inativa);
            await contexto.SaveChangesAsync();

            var ids = (await new EmpresaRepository(contexto).ListarAtivasAsync()).Select(e => e.Id).ToList();

            Assert.Contains(ativa.Id, ids);
            Assert.DoesNotContain(inativa.Id, ids);
        }
    }
}
