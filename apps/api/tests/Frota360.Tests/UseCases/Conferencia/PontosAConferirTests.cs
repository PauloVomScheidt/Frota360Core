using Frota360.Application.DTOs.Conferencia;
using Frota360.Application.DTOs.Custo.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Conferencia;
using Frota360.Application.UseCases.Custos.Queries.GetConferenciaDoCusto;
using Frota360.Application.UseCases.Rotas;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.ReadModels;
using NSubstitute;

namespace Frota360.Tests.UseCases.Conferencia
{
    /// <summary>RN38.</summary>
    public class PontosAConferirTests
    {
        private static readonly DateTime De = new(2026, 11, 1);
        private static readonly DateTime Fim = new(2026, 12, 1);
        private static readonly RecorteDaConferencia Novembro = new(new HashSet<int> { 1 }, De, Fim, new DateTime(2026, 12, 15));

        private static PontoDeRota Rota(DateTime em, bool aberta = true, int veiculo = 1)
            => new(1, veiculo, em, aberta ? null : em, 0, aberta ? null : 100, null, null);
        private static KmPorVeiculo Km(int id, int km = 10) => new(id, "V", $"PLACA{id}", km, 1);
        private static ConsumoPorVeiculo Consumo(int id, int abastecimentos) => new(id, "V", $"PLACA{id}", 10, 100, abastecimentos);
        private static PontoDeAbastecimento Abastecimento(int id, DateTime em, decimal litros = 90, bool conferido = false, int veiculo = 1)
            => new(id, veiculo, em, id * 100, litros, 50, conferido);
        private static int? Quantidade(PontoAConferirResponse? ponto) => ponto?.Quantidade;

        [Fact]
        public void SemPendencia_NaoHaPonto()
            => Assert.Empty(PontosAConferir.Reunir(PontosAConferir.ManutencaoSemCusto(0), PontosAConferir.CombustivelEmUmPosto([]),
                PontosAConferir.RotaAberta([], Novembro), PontosAConferir.VeiculoSemCategoria([])));

        [Fact]
        public void Texto_ConcordaComAQuantidade()
        {
            Assert.StartsWith("1 manutenção concluída está", PontosAConferir.ManutencaoSemCusto(1)!.Texto);
            Assert.StartsWith("2 manutenções concluídas estão", PontosAConferir.ManutencaoSemCusto(2)!.Texto);
        }

        [Fact]
        public void VeiculoSemAbastecimento_SoOQueRodou_EListaAtePlacas()
        {
            Assert.Equal("PLACA1 e PLACA2 rodaram sem abastecimento lançado. O custo real é maior.", PontosAConferir.VeiculoSemAbastecimento(
                [Km(1), Km(2), Km(3), Km(4, km: 0)],
                [new(1, "V", "P", OrigemCusto.Despesa, 10, 1), new(3, "V", "P", OrigemCusto.Abastecimento, 10, 1)])!.Texto);
            Assert.StartsWith("PLACA1, PLACA2, PLACA3, PLACA4, PLACA5 e mais 2 ", PontosAConferir.VeiculoSemAbastecimento(
                Enumerable.Range(1, 7).Select(i => Km(i)), [])!.Texto);
        }

        [Fact]
        public void RotaAberta_IgnoraADeHoje_AEncerrada_AFutura_EADeOutroVeiculo()
        {
            var hoje = Novembro with { Fim = null };

            Assert.Equal(1, Quantidade(PontosAConferir.RotaAberta(
                [Rota(new(2026, 10, 1)), Rota(new(2026, 11, 5), aberta: false), Rota(new(2026, 12, 1)), Rota(De, veiculo: 2)], Novembro)));
            Assert.Null(PontosAConferir.RotaAberta([Rota(hoje.Hoje.AddHours(8))], hoje));
            Assert.Equal(1, Quantidade(PontosAConferir.RotaAberta([Rota(hoje.Hoje.AddMinutes(-1))], hoje)));
        }

        [Fact]
        public void KmSemRota_SomaSoOsSemExplicacaoDoPeriodo()
        {
            PontoDeRota Trecho(int id, DateTime em, int de, int? explicado = null) => new(id, 1, em, em, de, de + 100, explicado, explicado is null ? null : "Oficina");
            PontoDeRota[] rotas =
            [
                Trecho(1, new(2026, 10, 1), 0), Trecho(2, new(2026, 10, 20), 200), Trecho(3, new(2026, 11, 5), 1_500),
                Trecho(4, new(2026, 11, 6), 1_650, explicado: 50), Trecho(5, new(2026, 12, 2), 1_900)
            ];
            var intervalos = IntervalosSemRota.Calcular(rotas, [new Veiculo { Id = 1, Quilometragem = 2_000 }]);

            var ponto = PontosAConferir.KmSemRota(intervalos, Novembro)!;

            Assert.Equal(1, ponto.Quantidade);
            Assert.StartsWith("1.200 km", ponto.Texto);
        }

        [Fact]
        public void AbastecimentoNaoConferido_AvaliaOHistorico_MasContaSoOPeriodo()
            => Assert.Equal(1, Quantidade(PontosAConferir.AbastecimentoNaoConferido(
                [
                    Abastecimento(1, new(2026, 10, 31)), Abastecimento(2, new(2026, 11, 10)), Abastecimento(3, new(2026, 11, 12), conferido: true),
                    Abastecimento(4, new(2026, 11, 15), litros: 20), Abastecimento(5, new(2026, 11, 20), veiculo: 2), Abastecimento(6, Fim)
                ], Novembro)));

        [Fact]
        public void PoucosAbastecimentos_PrecisaDeDoisParaTerConsumo()
            => Assert.Equal("PLACA1 tem um abastecimento só no período e fica fora do consumo médio.",
                PontosAConferir.PoucosAbastecimentos([Consumo(1, 1), Consumo(2, 2)])!.Texto);

        [Fact]
        public void ManutencaoSemPrevisao_SoAsFeitasNoPeriodo()
        {
            static Manutencao Feita(DateTime em, int? km = null) => new() { Status = StatusManutencao.Realizada, DataRealizacao = em, QuilometragemPrevista = km };

            Assert.Equal(1, Quantidade(PontosAConferir.ManutencaoSemPrevisao(
                [Feita(De), Feita(De, km: 100), Feita(Fim), new Manutencao()], De, Fim)));
        }

        private readonly ICustoRepository _custos = Substitute.For<ICustoRepository>();
        private readonly IVeiculoRepository _veiculos = Substitute.For<IVeiculoRepository>();
        private readonly IRotaRepository _rotas = Substitute.For<IRotaRepository>();
        private readonly IAbastecimentoRepository _abastecimentos = Substitute.For<IAbastecimentoRepository>();
        private readonly ICurrentUserService _usuario = Substitute.For<ICurrentUserService>();

        private async Task<IEnumerable<(string, int)>> Consultar(ResumoCustosRequest request)
        {
            _usuario.EmpresaId.Returns(7);
            _veiculos.GetAllAsync(7).Returns([new Veiculo { Id = 1, CategoriaVeiculoId = 5 }, new Veiculo { Id = 2 }]);
            _custos.ContarManutencoesSemCustoAsync(7, Arg.Any<FiltroCusto>()).Returns(new Dictionary<int, int> { [1] = 2, [2] = 1 });
            _custos.SomarKmPorVeiculoAsync(7, Arg.Any<FiltroCusto>()).Returns([Km(1)]);
            _custos.SomarPorVeiculoAsync(7, Arg.Any<FiltroCusto>()).Returns([]);
            _custos.SomarConsumoPorVeiculoAsync(7, Arg.Any<FiltroCusto>()).Returns([]);
            _abastecimentos.ListarPontosAsync(7, Arg.Any<IReadOnlyCollection<int>>()).Returns([]);
            _rotas.ListarPontosAsync(7, Arg.Any<int?>()).Returns([Rota(De), Rota(De, veiculo: 2)]);

            var pontos = await new GetConferenciaDoCustoHandler(_custos, _veiculos, _rotas, _abastecimentos, _usuario).HandleAsync(new(request));
            return pontos.Select(p => (p.Tipo, p.Quantidade));
        }

        [Fact]
        public async Task Custo_ReuneOsPontosDaFrota()
            => Assert.Equal([("ManutencaoSemCusto", 3), ("VeiculoSemAbastecimento", 1), ("RotaAberta", 2)], await Consultar(new()));

        [Fact]
        public async Task Custo_ComCategoria_SoOsVeiculosDela()
            => Assert.Contains(("RotaAberta", 1), await Consultar(new() { CategoriaVeiculoId = 5 }));

        [Fact]
        public async Task Custo_ComOrigem_NaoAcusaFaltaDeAbastecimento()
            => Assert.DoesNotContain(await Consultar(new() { Origem = "Manutencao" }), p => p.Item1 == "VeiculoSemAbastecimento");

        [Fact]
        public async Task Custo_ComMotorista_NaoHaOQueConferir()
            => Assert.Empty(await Consultar(new() { MotoristaId = 9 }));
    }
}
