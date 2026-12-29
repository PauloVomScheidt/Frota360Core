using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Infrastructure.Data;
using Frota360.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Frota360.IntegrationTests
{
    /// <summary>
    /// RN22 no banco: os índices únicos parciais fecham a corrida entre duas aberturas simultâneas,
    /// que a checagem do handler sozinha não pega.
    /// </summary>
    [Collection(BancoCollection.Nome)]
    public class RotaAbertaUnicaTests(BancoFixture fixture)
    {
        private sealed record Cenario(int EmpresaId, int VeiculoA, int VeiculoB, int MotoristaA, int MotoristaB);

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
            Usuario NovoMotorista() => new()
            {
                EmpresaId = empresa.Id,
                Nome = "Motorista",
                Email = Unicos.Email("rota"),
                SenhaHash = "$2a$11$abcdefghijklmnopqrstuv",
                Role = Roles.Motorista,
                DataInclusao = DateTime.Now
            };

            var (veiculoA, veiculoB) = (NovoVeiculo(), NovoVeiculo());
            var (motoristaA, motoristaB) = (NovoMotorista(), NovoMotorista());
            contexto.AddRange(veiculoA, veiculoB, motoristaA, motoristaB);
            await contexto.SaveChangesAsync();

            return new Cenario(empresa.Id, veiculoA.Id, veiculoB.Id, motoristaA.Id, motoristaB.Id);
        }

        private static Rota NovaRota(Cenario c, int veiculoId, int motoristaId, bool aberta = true) => new()
        {
            EmpresaId = c.EmpresaId,
            EnderecoPartida = "Joinville",
            EnderecoChegada = "Curitiba",
            CodigoVeiculo = veiculoId,
            CodigoMotorista = motoristaId,
            Ativo = aberta,
            DataInicio = DateTime.Now.AddHours(-2),
            DataFim = aberta ? null : DateTime.Now,
            KmInicial = 50_000,
            DataInclusao = DateTime.Now
        };

        [Fact]
        public async Task DuasRotasAbertasNoMesmoVeiculo_DevemSerRecusadas()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            var repositorio = new RotaRepository(contexto);
            await repositorio.AddAsync(NovaRota(c, c.VeiculoA, c.MotoristaA));

            await Assert.ThrowsAsync<DbUpdateException>(
                () => repositorio.AddAsync(NovaRota(c, c.VeiculoA, c.MotoristaB)));
        }

        [Fact]
        public async Task DuasRotasAbertasDoMesmoMotorista_DevemSerRecusadas()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            var repositorio = new RotaRepository(contexto);
            await repositorio.AddAsync(NovaRota(c, c.VeiculoA, c.MotoristaA));

            await Assert.ThrowsAsync<DbUpdateException>(
                () => repositorio.AddAsync(NovaRota(c, c.VeiculoB, c.MotoristaA)));
        }

        [Fact]
        public async Task VariasEncerradas_DevemConviverComUmaAberta()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            var repositorio = new RotaRepository(contexto);
            await repositorio.AddAsync(NovaRota(c, c.VeiculoA, c.MotoristaA, aberta: false));
            await repositorio.AddAsync(NovaRota(c, c.VeiculoA, c.MotoristaA, aberta: false));

            var primeira = await repositorio.AddAsync(NovaRota(c, c.VeiculoA, c.MotoristaA));
            primeira.Ativo = false;
            primeira.DataFim = DateTime.Now;
            await repositorio.UpdateAsync(primeira);
            await repositorio.AddAsync(NovaRota(c, c.VeiculoA, c.MotoristaA));

            Assert.Equal(4, await contexto.Rotas.CountAsync(r => r.EmpresaId == c.EmpresaId));
        }

        [Fact]
        public async Task ExisteRotaAtivaComVeiculo_DeveIgnorarARotaInformadaEOutraEmpresa()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            var outra = await MontarAsync(contexto);
            var repositorio = new RotaRepository(contexto);
            var rota = await repositorio.AddAsync(NovaRota(c, c.VeiculoA, c.MotoristaA));

            Assert.True(await repositorio.ExisteRotaAtivaComVeiculoAsync(c.EmpresaId, c.VeiculoA));
            Assert.False(await repositorio.ExisteRotaAtivaComVeiculoAsync(c.EmpresaId, c.VeiculoA, rota.Id));
            Assert.False(await repositorio.ExisteRotaAtivaComVeiculoAsync(c.EmpresaId, c.VeiculoB));
            Assert.False(await repositorio.ExisteRotaAtivaComVeiculoAsync(outra.EmpresaId, c.VeiculoA));
        }

        [Fact]
        public async Task CondutorNoMomento_DeveRespeitarHoraDiaSemHoraEEmpresa()
        {
            await using var contexto = fixture.CriarContexto();
            var c = await MontarAsync(contexto);
            var outra = await MontarAsync(contexto);
            var repositorio = new RotaRepository(contexto);
            var dia = new DateTime(2026, 11, 10);

            async Task<int> Gravar(DateTime inicio, DateTime? fim)
            {
                var rota = NovaRota(c, c.VeiculoA, c.MotoristaA, aberta: fim is null);
                (rota.DataInicio, rota.DataFim) = (inicio, fim);
                return (await repositorio.AddAsync(rota)).Id;
            }

            var comHora = await Gravar(dia.AddHours(8), dia.AddHours(12));
            var viraANoite = await Gravar(dia.AddHours(22), dia.AddDays(1).AddHours(5));
            var soODia = await Gravar(dia.AddDays(5), dia.AddDays(5));
            var aberta = await Gravar(dia.AddDays(8).AddHours(7), null);

            async Task<int[]> No(DateTime momento, int? empresaId = null, int? veiculoId = null) =>
                [.. (await repositorio.ListarNoMomentoAsync(empresaId ?? c.EmpresaId, veiculoId ?? c.VeiculoA, momento)).Select(r => r.Id)];

            Assert.Equal([comHora], await No(dia.AddHours(10)));
            Assert.Empty(await No(dia.AddHours(15)));
            Assert.Equal([viraANoite], await No(dia.AddDays(1).AddHours(2)));
            Assert.Equal([soODia], await No(dia.AddDays(5).AddHours(18)));
            Assert.Empty(await No(dia.AddDays(6).AddHours(1)));
            Assert.Equal([aberta], await No(dia.AddDays(20)));
            Assert.Empty(await No(dia.AddHours(10), empresaId: outra.EmpresaId));
            Assert.Empty(await No(dia.AddHours(10), veiculoId: c.VeiculoB));

            var anterior = await repositorio.GetAnteriorAoMomentoAsync(c.EmpresaId, c.VeiculoA, dia.AddHours(15));
            var seguinte = await repositorio.GetSeguinteAoMomentoAsync(c.EmpresaId, c.VeiculoA, dia.AddHours(15));
            Assert.Equal(comHora, anterior?.Id);
            Assert.Equal("Motorista", anterior?.Motorista?.Nome);
            Assert.Equal(viraANoite, seguinte?.Id);
            Assert.Null(await repositorio.GetAnteriorAoMomentoAsync(outra.EmpresaId, c.VeiculoA, dia.AddHours(15)));
        }

        [Fact]
        public async Task PontosERotasPorId_DevemRespeitarEmpresaEVeiculo()
        {
            await using var contexto = fixture.CriarContexto();
            var (c, outra) = (await MontarAsync(contexto), await MontarAsync(contexto));
            var repositorio = new RotaRepository(contexto);
            var a = NovaRota(c, c.VeiculoA, c.MotoristaA, aberta: false);
            (a.KmFinal, a.KmSemRotaExplicado, a.ExplicacaoKmSemRota) = (50_100, 80, "Oficina");
            await repositorio.AddAsync(a);
            var b = await repositorio.AddAsync(NovaRota(c, c.VeiculoB, c.MotoristaB));
            var alheia = await repositorio.AddAsync(NovaRota(outra, outra.VeiculoA, outra.MotoristaA));

            Assert.Equal([a.Id, b.Id], (await repositorio.ListarPontosAsync(c.EmpresaId)).Select(p => p.Id).Order());
            var ponto = Assert.Single(await repositorio.ListarPontosAsync(c.EmpresaId, c.VeiculoA));
            Assert.Equal((50_100, 80, "Oficina", false), (ponto.KmFinal, ponto.KmSemRotaExplicado, ponto.ExplicacaoKmSemRota, ponto.Aberta));
            Assert.Equal(a.Id, Assert.Single(await repositorio.ListarPorIdsAsync(c.EmpresaId, [a.Id, alheia.Id])).Id);
        }
    }
}
