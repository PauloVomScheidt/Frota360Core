using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Infrastructure.Repositories;

namespace Frota360.IntegrationTests
{
    [Collection(BancoCollection.Nome)]
    public class IndicadorRepositoryTests(BancoFixture fixture)
    {
        [Fact]
        public async Task OdometroNoFimDoMes_ManutencoesDoPeriodo_EMeta()
        {
            await using var contexto = fixture.CriarContexto();
            var fim = new DateTime(2026, 11, 30);

            var (empresa, outra) = (new Empresa { Nome = Unicos.Texto("Empresa"), DataInclusao = fim }, new Empresa { Nome = Unicos.Texto("Outra"), DataInclusao = fim });
            contexto.AddRange(empresa, outra);
            await contexto.SaveChangesAsync();
            Assert.Equal(90, empresa.Metas.ManutencaoNoPrazo);

            Veiculo Novo() => new() { EmpresaId = empresa.Id, NomeVeiculo = "Strada", MarcaVeiculo = "Fiat", Placa = Unicos.Placa(), Quilometragem = 9_000, DataInclusao = fim };
            var (carro, semLeitura) = (Novo(), Novo());
            var tipo = new TipoManutencao { EmpresaId = empresa.Id, Nome = "Óleo", IntervaloKm = 1_000, DataInclusao = fim };
            var motorista = new Usuario { EmpresaId = empresa.Id, Nome = "M", Email = Unicos.Email("ind"), SenhaHash = "x", Role = Roles.Motorista, DataInclusao = fim };
            contexto.AddRange(carro, semLeitura, tipo, motorista);
            await contexto.SaveChangesAsync();

            Rota Viagem(DateTime de, DateTime ate, int kmDe, int kmAte) => new()
            {
                EmpresaId = empresa.Id, CodigoVeiculo = carro.Id, CodigoMotorista = motorista.Id, EnderecoPartida = "A", EnderecoChegada = "B",
                DataInicio = de, DataFim = ate, KmInicial = kmDe, KmFinal = kmAte, Ativo = false, DataInclusao = de
            };
            Manutencao Item(StatusManutencao status, DateTime? em, int? km) => new()
            {
                EmpresaId = empresa.Id, VeiculoId = carro.Id, TipoManutencaoId = tipo.Id, Status = status, QuilometragemPrevista = km ?? 8_000,
                DataRealizacao = em, QuilometragemRealizada = km, DataInclusao = fim.AddMonths(-3)
            };
            contexto.AddRange(
                Viagem(fim.AddDays(-5), fim.AddDays(-5).AddHours(3), 5_000, 5_300),
                Viagem(fim.AddHours(20), fim.AddHours(26), 5_300, 5_900),
                Item(StatusManutencao.Pendente, null, null),
                Item(StatusManutencao.Realizada, fim.AddDays(-2), 5_200),
                Item(StatusManutencao.Realizada, fim.AddDays(2), 6_000),
                Item(StatusManutencao.Realizada, fim.AddMonths(-3), 2_000),
                Item(StatusManutencao.Cancelada, null, 7_000));
            await contexto.SaveChangesAsync();
            contexto.ChangeTracker.Clear();

            var veiculos = new VeiculoRepository(contexto);
            Assert.Equal(5_300, Assert.Single(await veiculos.ListarOdometrosAteAsync(empresa.Id, fim)).Value);
            Assert.Equal(6_000, (await veiculos.ListarOdometrosAteAsync(empresa.Id, fim.AddDays(2)))[carro.Id]);
            Assert.Empty(await veiculos.ListarOdometrosAteAsync(outra.Id, fim));

            var porMes = await veiculos.ListarOdometroPorMesAsync(empresa.Id, carro.Id);
            Assert.Equal(porMes.OrderBy(m => m.Ano).ThenBy(m => m.Mes), porMes);
            Assert.Equal(6_000, porMes[^1].Quilometragem);
            Assert.All(porMes, m => Assert.True(m.Primeira <= m.Ultima && m.Primeira.Month == m.Mes));
            Assert.Empty(await veiculos.ListarOdometroPorMesAsync(outra.Id, carro.Id));

            var manutencoes = new ManutencaoRepository(contexto);
            var lista = await manutencoes.ListarParaIndicadorAsync(empresa.Id, new DateTime(2026, 11, 1));
            Assert.Equal(3, lista.Count);
            Assert.All(lista, m => Assert.NotNull(m.Veiculo));
            Assert.Empty(await manutencoes.ListarParaIndicadorAsync(outra.Id, new DateTime(2026, 11, 1)));

            var empresas = new EmpresaRepository(contexto);
            await empresas.AlterarMetasAsync(empresa.Id, new MetasDosIndicadores { ManutencaoNoPrazo = 95, KmSemRota = 6, PrecoDoCombustivel = 4, UsoDaFrota = 75, CustoPorKm = 25 });
            var alteradas = (await empresas.GetByIdAsync(empresa.Id))!.Metas;
            Assert.Equal((95, 6, 4, 75, 25), (alteradas.ManutencaoNoPrazo, alteradas.KmSemRota, alteradas.PrecoDoCombustivel, alteradas.UsoDaFrota, alteradas.CustoPorKm));
            var iniciais = (await empresas.GetByIdAsync(outra.Id))!.Metas;
            Assert.Equal((90, 5, 3, 70, 20), (iniciais.ManutencaoNoPrazo, iniciais.KmSemRota, iniciais.PrecoDoCombustivel, iniciais.UsoDaFrota, iniciais.CustoPorKm));
        }

        [Fact]
        public async Task SomarPorPosto_DeveSomarPorCombustivelEPosto_NoPeriodoENaEmpresa()
        {
            await using var contexto = fixture.CriarContexto();
            var dia = new DateTime(2026, 11, 1);
            var (empresa, outra) = (new Empresa { Nome = Unicos.Texto("Empresa"), DataInclusao = dia }, new Empresa { Nome = Unicos.Texto("Outra"), DataInclusao = dia });
            contexto.AddRange(empresa, outra);
            await contexto.SaveChangesAsync();

            var veiculo = new Veiculo { EmpresaId = empresa.Id, NomeVeiculo = "V", MarcaVeiculo = "M", Placa = Unicos.Placa(), DataInclusao = dia };
            var pessoa = new Usuario { EmpresaId = empresa.Id, Nome = "P", Email = Unicos.Email("posto"), SenhaHash = "x", Role = Roles.Motorista, DataInclusao = dia };
            var diesel = new TipoCombustivel { EmpresaId = empresa.Id, Nome = "Diesel", DataInclusao = dia };
            var (caro, barato) = (new Posto { EmpresaId = empresa.Id, Nome = "Caro", DataInclusao = dia }, new Posto { EmpresaId = empresa.Id, Nome = "Barato", DataInclusao = dia });
            contexto.AddRange(veiculo, pessoa, diesel, caro, barato);
            await contexto.SaveChangesAsync();

            Abastecimento Novo(Posto posto, decimal litros, decimal valor, DateTime em) => new()
            {
                EmpresaId = empresa.Id, VeiculoId = veiculo.Id, MotoristaId = pessoa.Id, UsuarioId = pessoa.Id, TipoCombustivelId = diesel.Id, PostoId = posto.Id,
                Litros = litros, ValorLitro = valor / litros, Valor = valor, Odometro = 1, NotaFiscal = "1", DataAbastecimento = em, DataInclusao = em
            };
            contexto.AddRange(
                Novo(caro, 10, 70, dia), Novo(caro, 30, 210, dia.AddDays(29).AddHours(23)), Novo(barato, 20, 120, dia.AddDays(3)),
                Novo(barato, 99, 999, dia.AddMonths(1)), Novo(barato, 99, 999, dia.AddMinutes(-1)));
            await contexto.SaveChangesAsync();

            var repositorio = new AbastecimentoRepository(contexto);
            var gastos = (await repositorio.SomarPorPostoAsync(empresa.Id, dia, dia.AddMonths(1))).OrderBy(g => g.PostoNome).ToList();

            Assert.Equal([("Barato", 20m, 120m), ("Caro", 40m, 280m)], gastos.Select(g => (g.PostoNome, g.Litros, g.Valor)));
            Assert.All(gastos, g => Assert.Equal("Diesel", g.TipoCombustivelNome));
            Assert.Empty(await repositorio.SomarPorPostoAsync(outra.Id, dia, dia.AddMonths(1)));
        }
    }
}
