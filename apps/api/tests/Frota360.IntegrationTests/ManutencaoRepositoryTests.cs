using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Infrastructure.Data;
using Frota360.Infrastructure.Repositories;

namespace Frota360.IntegrationTests
{
    [Collection(BancoCollection.Nome)]
    public class ManutencaoRepositoryTests(BancoFixture fixture)
    {
        private sealed record Cenario(int EmpresaId, int AtivoId, int InativoId, int TipoId);

        private static async Task<Cenario> MontarAsync(Frota360DbContext contexto)
        {
            var empresa = new Empresa { Nome = Unicos.Texto("Empresa"), DataInclusao = DateTime.Now };
            contexto.Empresas.Add(empresa);
            await contexto.SaveChangesAsync();

            Veiculo NovoVeiculo() => new()
            {
                EmpresaId = empresa.Id,
                NomeVeiculo = "Volvo FH",
                MarcaVeiculo = "Volvo",
                Placa = Unicos.Placa(),
                Quilometragem = 50_000,
                DataInclusao = DateTime.Now
            };

            var (ativo, inativo) = (NovoVeiculo(), NovoVeiculo());
            var tipo = new TipoManutencao { EmpresaId = empresa.Id, Nome = "Troca de óleo", IntervaloMeses = 6, DataInclusao = DateTime.Now };
            contexto.AddRange(ativo, inativo, tipo);
            await contexto.SaveChangesAsync();

            inativo.Ativo = false;
            await contexto.SaveChangesAsync();

            return new Cenario(empresa.Id, ativo.Id, inativo.Id, tipo.Id);
        }

        private static Manutencao Nova(Cenario c, int veiculoId, StatusManutencao status = StatusManutencao.Pendente) => new()
        {
            EmpresaId = c.EmpresaId,
            VeiculoId = veiculoId,
            TipoManutencaoId = c.TipoId,
            QuilometragemPrevista = 60_000,
            Status = status,
            DataRealizacao = status == StatusManutencao.Realizada ? DateTime.Now : null,
            DataInclusao = DateTime.Now
        };

        [Fact]
        public async Task PendenciaDeVeiculoInativo_SoApareceQuandoOFiltroPedeOVeiculo()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            contexto.AddRange(Nova(c, c.AtivoId), Nova(c, c.InativoId), Nova(c, c.InativoId, StatusManutencao.Realizada));
            await contexto.SaveChangesAsync();
            var repositorio = new ManutencaoRepository(contexto);

            var (frota, total) = await repositorio.ConsultarAsync(c.EmpresaId, new FiltroManutencao(1, 50));
            var (doInativo, _) = await repositorio.ConsultarAsync(c.EmpresaId, new FiltroManutencao(1, 50, c.InativoId));

            Assert.Equal(2, total);
            Assert.DoesNotContain(frota, m => m.VeiculoId == c.InativoId && m.Status == StatusManutencao.Pendente);
            Assert.Contains(frota, m => m.VeiculoId == c.InativoId && m.Status == StatusManutencao.Realizada);
            Assert.Equal(2, doInativo.Count);
            Assert.Equal(c.AtivoId, Assert.Single(await repositorio.ListarPendentesAsync(c.EmpresaId)).VeiculoId);
        }

        [Fact]
        public async Task ConcluirEAgendar_DeveGravarAsDuas()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            var repositorio = new ManutencaoRepository(contexto);
            var id = (await repositorio.AddAsync(Nova(c, c.AtivoId))).Id;

            var atual = await repositorio.GetByIdAsync(id, c.EmpresaId);
            atual!.Status = StatusManutencao.Realizada;
            var proxima = Nova(c, c.AtivoId);
            await repositorio.ConcluirEAgendarAsync(atual, proxima);

            await using var limpo = fixture.CriarContexto();
            var relido = new ManutencaoRepository(limpo);
            Assert.Equal(StatusManutencao.Realizada, (await relido.GetByIdAsync(id, c.EmpresaId))!.Status);
            Assert.Equal(StatusManutencao.Pendente, (await relido.GetByIdAsync(proxima.Id, c.EmpresaId))!.Status);
        }

        [Fact]
        public async Task ConcluirEAgendar_QuandoAProximaFalha_NaoDeveConcluir()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            var repositorio = new ManutencaoRepository(contexto);
            var id = (await repositorio.AddAsync(Nova(c, c.AtivoId))).Id;

            var atual = await repositorio.GetByIdAsync(id, c.EmpresaId);
            atual!.Status = StatusManutencao.Realizada;
            var proxima = Nova(c, c.AtivoId);
            proxima.TipoManutencaoId = int.MaxValue;
            await Assert.ThrowsAnyAsync<Exception>(() => repositorio.ConcluirEAgendarAsync(atual, proxima));

            await using var limpo = fixture.CriarContexto();
            Assert.Equal(StatusManutencao.Pendente, (await new ManutencaoRepository(limpo).GetByIdAsync(id, c.EmpresaId))!.Status);
        }

        [Fact]
        public async Task GetUltimaRealizada_DeveTrazerAMaiorQuilometragemEIgnorarPendente()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            foreach (var km in new[] { 10_300, 20_100, 5_000 })
            {
                var feita = Nova(c, c.AtivoId, StatusManutencao.Realizada);
                feita.QuilometragemRealizada = km;
                contexto.Add(feita);
            }
            contexto.Add(Nova(c, c.InativoId));
            await contexto.SaveChangesAsync();
            var repositorio = new ManutencaoRepository(contexto);

            Assert.Equal(20_100, (await repositorio.GetUltimaRealizadaAsync(c.EmpresaId, c.AtivoId, c.TipoId))!.QuilometragemRealizada);
            Assert.Null(await repositorio.GetUltimaRealizadaAsync(c.EmpresaId, c.InativoId, c.TipoId));
            Assert.Null(await repositorio.GetUltimaRealizadaAsync(c.EmpresaId + 1, c.AtivoId, c.TipoId));
        }

        [Fact]
        public async Task ExisteDuplicada_SemKm_DeveContarSoAsPendentesTambemSemKm()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            var repositorio = new ManutencaoRepository(contexto);
            var soPrazo = Nova(c, c.AtivoId);
            (soPrazo.QuilometragemPrevista, soPrazo.DataPrevista) = (null, DateTime.Now.Date.AddDays(10));
            var id = (await repositorio.AddAsync(soPrazo)).Id;
            await repositorio.AddAsync(Nova(c, c.InativoId));

            Assert.True(await repositorio.ExisteDuplicadaAsync(c.EmpresaId, c.AtivoId, c.TipoId, null));
            Assert.False(await repositorio.ExisteDuplicadaAsync(c.EmpresaId, c.AtivoId, c.TipoId, 80_000));
            Assert.False(await repositorio.ExisteDuplicadaAsync(c.EmpresaId, c.AtivoId, c.TipoId, null, ignorarId: id));
            Assert.False(await repositorio.ExisteDuplicadaAsync(c.EmpresaId, c.InativoId, c.TipoId, null));
        }

        [Fact]
        public async Task ExisteComVeiculo_DeveRespeitarAEmpresa()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            var repositorio = new ManutencaoRepository(contexto);
            await repositorio.AddAsync(Nova(c, c.AtivoId));

            Assert.True(await repositorio.ExisteComVeiculoAsync(c.EmpresaId, c.AtivoId));
            Assert.False(await repositorio.ExisteComVeiculoAsync(c.EmpresaId, c.InativoId));
            Assert.False(await repositorio.ExisteComVeiculoAsync(c.EmpresaId + 1, c.AtivoId));
        }
    }
}
