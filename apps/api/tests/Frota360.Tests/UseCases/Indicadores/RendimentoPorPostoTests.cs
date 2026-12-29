using Frota360.Application.DTOs.Indicador.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Indicadores;
using Frota360.Application.UseCases.Indicadores.Queries.GetPrecoDoCombustivel;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.ReadModels;
using NSubstitute;

namespace Frota360.Tests.UseCases.Indicadores
{
    /// <summary>RN40.</summary>
    public class RendimentoPorPostoTests
    {
        private const int Diesel = 1;
        private const int PostoA = 1;
        private const int PostoB = 2;
        private static readonly DateTime De = new(2026, 7, 1);
        private static readonly DateTime Fim = new(2027, 1, 1);

        /// <summary>Alterna os postos a cada 5 dias; o trecho depois do posto A roda <paramref name="kmComA"/>.</summary>
        private static List<PontoDeAbastecimento> Alternados(int veiculo, int quantidade, int kmComA, int kmComB, decimal litros = 50, int? capacidade = 60)
        {
            var pontos = new List<PontoDeAbastecimento>();
            var odometro = 10_000;
            for (var i = 0; i < quantidade; i++)
            {
                var posto = i % 2 == 0 ? PostoA : PostoB;
                pontos.Add(new(veiculo * 1_000 + i, veiculo, De.AddDays(i * 5), odometro, litros, capacidade, false, Diesel, posto));
                odometro += posto == PostoA ? kmComA : kmComB;
            }
            return pontos;
        }

        private static RendimentoNoPosto No(int posto, IReadOnlyCollection<PontoDeAbastecimento> pontos)
            => RendimentoPorPosto.Medir(pontos, De, Fim).Single(r => r.PostoId == posto);

        [Fact]
        public void OTrechoContaParaOPostoDoAbastecimentoAnterior()
        {
            var pontos = Alternados(1, 21, kmComA: 550, kmComB: 500);

            Assert.Equal(new RendimentoNoPosto(Diesel, PostoA, 10, 10m), No(PostoA, pontos));
            Assert.Equal(SituacaoDoRendimento.RendeMais, No(PostoA, pontos).Situacao);
            Assert.Equal((-9.1m, SituacaoDoRendimento.RendeMenos), (No(PostoB, pontos).Diferenca!.Value, No(PostoB, pontos).Situacao));
        }

        [Theory]
        [InlineData(525, SituacaoDoRendimento.RendeMais)]
        [InlineData(524, SituacaoDoRendimento.SemDiferenca)]
        [InlineData(500, SituacaoDoRendimento.SemDiferenca)]
        [InlineData(475, SituacaoDoRendimento.RendeMenos)]
        public void DiferencaAbaixoDeCincoPorCento_NaoERelevante(int kmComA, SituacaoDoRendimento esperada)
            => Assert.Equal(esperada, No(PostoA, Alternados(1, 21, kmComA, kmComB: 500)).Situacao);

        [Fact]
        public void VeiculoPesadoConcentradoEmUmPosto_NaoFazOPostoParecerPior()
        {
            List<PontoDeAbastecimento> pontos =
            [
                .. Alternados(1, 21, 500, 500),
                .. Alternados(2, 21, 150, 150),
                .. Alternados(3, 30, 150, 150).Select(p => p with { PostoId = PostoB })
            ];

            Assert.Equal((0m, 0m), (No(PostoA, pontos).Diferenca!.Value, No(PostoB, pontos).Diferenca!.Value));
            Assert.Equal(49, No(PostoB, pontos).Trechos);
        }

        [Fact]
        public void PoucosTrechosEmQualquerDosLados_NaoCompara()
        {
            var dezContraNove = No(PostoA, Alternados(1, 20, 550, 500));
            Assert.Equal((10, SituacaoDoRendimento.PoucosRegistros), (dezContraNove.Trechos, dezContraNove.Situacao));

            var quaseSoNoA = Alternados(1, 30, 550, 500).Select((p, i) => p with { PostoId = i == 5 ? PostoB : PostoA }).ToList();
            Assert.Equal((28, SituacaoDoRendimento.PoucosRegistros), (No(PostoA, quaseSoNoA).Trechos, No(PostoA, quaseSoNoA).Situacao));

            var soNoA = Alternados(1, 30, 500, 500).Select(p => p with { PostoId = PostoA }).ToList();
            Assert.Equal((29, null), (No(PostoA, soNoA).Trechos, No(PostoA, soNoA).Diferenca));
        }

        [Fact]
        public void TrechoQueNaoDizNadaDoPosto_FicaForaDaConta()
        {
            var pontos = Alternados(1, 21, 500, 500);
            Assert.Equal((10, 10), Contar(pontos));

            Assert.Equal((9, 9), Contar(TrocarUm(pontos, p => p with { TipoCombustivelId = 2 })));
            Assert.Equal((9, 9), Contar(TrocarUm(pontos, p => p with { Litros = 90, Conferido = true })));
            Assert.Equal((9, 10), Contar(TrocarUm(pontos, p => p with { CapacidadeTanque = 101 })));
            Assert.Equal((10, 10), Contar(TrocarUm(pontos, p => p with { CapacidadeTanque = null })));
        }

        [Fact]
        public void SoContaOPeriodo()
        {
            var pontos = Alternados(1, 21, 500, 500);
            var medidos = RendimentoPorPosto.Medir(pontos, De.AddDays(5), De.AddDays(20));

            Assert.Equal([(PostoB, 1), (PostoA, 1)], medidos.Select(r => (r.PostoId, r.Trechos)));
            Assert.Empty(RendimentoPorPosto.Medir([], De, Fim));
        }

        [Fact]
        public async Task Consulta_MedeSeisMeses_EListaTambemOPostoSemMedida()
        {
            var (abastecimentos, empresas, usuario) = (Substitute.For<IAbastecimentoRepository>(), Substitute.For<IEmpresaRepository>(), Substitute.For<ICurrentUserService>());
            usuario.EmpresaId.Returns(7);
            empresas.GetByIdAsync(7).Returns(new Empresa());
            abastecimentos.SomarPorPostoAsync(default, default, default).ReturnsForAnyArgs([]);
            abastecimentos.SomarPorPostoAsync(7, De, Fim).Returns([Uso(3), Uso(PostoB), Uso(PostoA)]);
            abastecimentos.ListarPontosAsync(7).Returns(Alternados(1, 21, 550, 500));

            var resposta = await new GetPrecoDoCombustivelHandler(abastecimentos, empresas, usuario)
                .HandleAsync(new(new ConsultarIndicadorRequest { Ano = 2026, Mes = 12 }));

            Assert.Equal(
                [("Posto 1", 10, 10m, "RendeMais"), ("Posto 2", 10, -9.1m, "RendeMenos"), ("Posto 3", 0, null, "PoucosRegistros")],
                resposta.Rendimento.Select(r => (r.PostoNome, r.AbastecimentosMedidos, r.Diferenca, r.Situacao)));
        }

        private static GastoPorPosto Uso(int posto) => new(Diesel, "Diesel", posto, $"Posto {posto}", 100, 600);

        /// <summary>O 11º, do posto A: o trecho que chega nele é do posto B.</summary>
        private static List<PontoDeAbastecimento> TrocarUm(List<PontoDeAbastecimento> pontos, Func<PontoDeAbastecimento, PontoDeAbastecimento> troca)
            => [.. pontos.Select((p, i) => i == 10 ? troca(p) : p)];

        private static (int A, int B) Contar(List<PontoDeAbastecimento> pontos)
        {
            var doDiesel = RendimentoPorPosto.Medir(pontos, De, Fim).Where(r => r.TipoCombustivelId == Diesel).ToDictionary(r => r.PostoId, r => r.Trechos);
            return (doDiesel[PostoA], doDiesel[PostoB]);
        }
    }
}
