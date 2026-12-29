using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Infrastructure.Data;
using Frota360.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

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
        public async Task Lote_DeveGravarNovasConcluidasEOdometroJuntosOuNada()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            var pendente = Nova(c, c.AtivoId);
            contexto.Add(pendente);
            await contexto.SaveChangesAsync();
            contexto.ChangeTracker.Clear();

            async Task GravarAsync(int tipoDaNova)
            {
                await using var doLote = fixture.CriarContexto();
                var repositorio = new ManutencaoRepository(doLote);
                var veiculo = Assert.Single(await new VeiculoRepository(doLote).ListarPorIdsAsync(c.EmpresaId, [c.AtivoId]));
                var concluida = Assert.Single(await repositorio.ListarPorIdsAsync(c.EmpresaId, [pendente.Id]));
                concluida.Status = StatusManutencao.Realizada;
                concluida.Custo = 333.34m;
                veiculo.Quilometragem = 70_000;
                var nova = Nova(c, c.AtivoId);
                nova.TipoManutencaoId = tipoDaNova;
                await repositorio.GravarLoteAsync([nova]);
            }

            await Assert.ThrowsAnyAsync<Exception>(() => GravarAsync(int.MaxValue));
            Assert.Equal(StatusManutencao.Pendente, (await contexto.Manutencoes.AsNoTracking().SingleAsync(m => m.EmpresaId == c.EmpresaId)).Status);
            Assert.Equal(50_000, (await contexto.Veiculos.AsNoTracking().SingleAsync(v => v.Id == c.AtivoId)).Quilometragem);

            await GravarAsync(c.TipoId);
            var gravadas = await contexto.Manutencoes.AsNoTracking().Where(m => m.EmpresaId == c.EmpresaId).OrderBy(m => m.Id).ToListAsync();
            Assert.Equal([StatusManutencao.Realizada, StatusManutencao.Pendente], gravadas.Select(m => m.Status));
            Assert.Equal(333.34m, gravadas[0].Custo);
            Assert.Equal(70_000, (await contexto.Veiculos.AsNoTracking().SingleAsync(v => v.Id == c.AtivoId)).Quilometragem);

            Assert.Empty(await new ManutencaoRepository(contexto).ListarPorIdsAsync(c.EmpresaId + 1_000_000, [pendente.Id]));
            Assert.Empty(await new VeiculoRepository(contexto).ListarPorIdsAsync(c.EmpresaId + 1_000_000, [c.AtivoId]));
        }

        [Fact]
        public async Task UltimasRealizadas_DeveTrazerUmaPorVeiculoAMaiorQuilometragem()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            Manutencao Feita(int veiculoId, int? km)
            {
                var m = Nova(c, veiculoId, StatusManutencao.Realizada);
                m.QuilometragemRealizada = km;
                return m;
            }
            contexto.AddRange(Feita(c.AtivoId, 30_000), Feita(c.AtivoId, 45_000), Feita(c.AtivoId, null), Feita(c.InativoId, 10_000), Nova(c, c.AtivoId));
            await contexto.SaveChangesAsync();
            var repositorio = new ManutencaoRepository(contexto);

            var ultimas = await repositorio.ListarUltimasRealizadasAsync(c.EmpresaId, c.TipoId);

            Assert.Equal([10_000, 45_000], ultimas.Select(m => m.QuilometragemRealizada!.Value).Order());
            Assert.Empty(await repositorio.ListarUltimasRealizadasAsync(c.EmpresaId + 1_000_000, c.TipoId));
        }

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

        [Fact]
        public async Task Importacao_DeveGravarVeiculoManutencaoEOdometroJuntosOuNada()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            contexto.ChangeTracker.Clear();
            var placa = Unicos.Placa();

            async Task GravarAsync(int tipoDaUltima)
            {
                await using var daImportacao = fixture.CriarContexto();
                var existente = Assert.Single(await new VeiculoRepository(daImportacao).ListarPorIdsAsync(c.EmpresaId, [c.AtivoId]));
                existente.Quilometragem = 70_000;
                var novo = new Veiculo { EmpresaId = c.EmpresaId, NomeVeiculo = "Strada", MarcaVeiculo = "Fiat", Placa = placa, DataInclusao = DateTime.Now };
                var doNovo = Nova(c, 0);
                doNovo.Veiculo = novo;
                var doExistente = Nova(c, c.AtivoId);
                doExistente.TipoManutencaoId = tipoDaUltima;
                await new ManutencaoRepository(daImportacao).GravarImportacaoAsync([novo], [doNovo, doExistente]);
            }

            await Assert.ThrowsAnyAsync<Exception>(() => GravarAsync(int.MaxValue));
            Assert.False(await contexto.Veiculos.AnyAsync(v => v.Placa == placa));
            Assert.Equal(50_000, (await contexto.Veiculos.AsNoTracking().SingleAsync(v => v.Id == c.AtivoId)).Quilometragem);

            await GravarAsync(c.TipoId);
            var novoId = (await contexto.Veiculos.AsNoTracking().SingleAsync(v => v.Placa == placa)).Id;
            var repositorio = new ManutencaoRepository(contexto);
            Assert.Equal(2, (await repositorio.ListarDosVeiculosAsync(c.EmpresaId, [novoId, c.AtivoId])).Count);
            Assert.Empty(await repositorio.ListarDosVeiculosAsync(c.EmpresaId + 1_000_000, [novoId]));
        }
    }
}
