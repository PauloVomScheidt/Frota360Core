using Frota360.Application.UseCases.Abastecimentos;
using Frota360.Domain.Common;

namespace Frota360.Tests.UseCases.Abastecimentos
{
    public class RegrasDeConsumoTests
    {
        private static readonly DateTime Inicio = new(2026, 10, 1);

        private static PontoDeAbastecimento Ponto(int id, int dia, int odometro, decimal litros = 50m, int? capacidade = null)
            => new(id, 1, Inicio.AddDays(dia), odometro, litros, capacidade, false);

        /// <summary>Trechos de 500 km com 50 L: 10 km/l cravados.</summary>
        private static List<PontoDeAbastecimento> Historico(int trechos)
            => [.. Enumerable.Range(0, trechos + 1).Select(i => Ponto(i + 1, i * 7, 100_000 + i * 500))];

        private static IReadOnlyList<string> AvisosDoUltimo(List<PontoDeAbastecimento> historico, PontoDeAbastecimento ponto)
            => RegrasDeConsumo.Avaliar([.. historico, ponto]).GetValueOrDefault(ponto.Id, []);

        [Fact]
        public void HistoricoRegular_NaoDeveAvisarNada()
            => Assert.Empty(RegrasDeConsumo.Avaliar(Historico(12)));

        [Theory]
        [InlineData(105, 100, false)]
        [InlineData(105.001, 100, true)]
        [InlineData(500, null, false)]
        public void LitrosAcimaDoTanque_SoAlemDaFolgaEComCapacidadeCadastrada(double litros, int? capacidade, bool avisa)
        {
            var avisos = AvisosDoUltimo([], Ponto(9, 0, 100_000, (decimal)litros, capacidade));

            Assert.Equal(avisa, avisos.Count == 1);
            if (avisa)
                Assert.Contains("tanque de 100 L", avisos[0]);
        }

        [Fact]
        public void OdometroMenorQueODeDataAnterior_DeveAvisar()
        {
            var aviso = Assert.Single(AvisosDoUltimo(Historico(2), Ponto(9, 20, 100_900)));

            Assert.Contains("101.000 km", aviso);
            Assert.Contains("15/10/2026", aviso);
        }

        [Fact]
        public void OdometroMaiorQueODeDataPosterior_DeveAvisar()
            => Assert.Contains("maior", Assert.Single(AvisosDoUltimo(Historico(2), Ponto(9, 10, 101_200))));

        [Fact]
        public void LancamentoRetroativoCoerente_NaoDeveAvisar()
            => Assert.Empty(AvisosDoUltimo(Historico(2), Ponto(9, 10, 100_700, 20m)));

        [Fact]
        public void MesmoDia_NaoDizAOrdem_ENaoDeveAvisar()
            => Assert.Empty(AvisosDoUltimo(Historico(2), Ponto(9, 14, 100_900, 40m)));

        [Fact]
        public void ErroDeDigitacao_NaoDeveContaminarOHistoricoSeguinte()
        {
            var historico = Historico(10);
            historico[4] = historico[4] with { Odometro = 1_020_000 };

            Assert.Equal([5, 6], RegrasDeConsumo.Avaliar(historico).Keys.Order());
        }

        [Theory]
        [InlineData(1, 1_500, false)]
        [InlineData(1, 1_501, true)]
        [InlineData(0, 1_501, true)]
        [InlineData(3, 4_500, false)]
        [InlineData(3, 4_501, true)]
        public void SaltoDeOdometro_ConsideraOsDiasEntreOsAbastecimentos(int dias, int km, bool avisa)
            => Assert.Equal(avisa, AvisosDoUltimo([Ponto(1, 0, 100_000)], Ponto(9, dias, 100_000 + km)).Count == 1);

        [Theory]
        [InlineData(700, null)]
        [InlineData(699, "abaixo")]
        [InlineData(1_300, null)]
        [InlineData(1_301, "acima")]
        public void ConsumoForaDoPadrao_SoAlemDaTolerancia(int km, string? sentido)
        {
            var avisos = AvisosDoUltimo(Historico(5), Ponto(9, 45, 102_500 + km, 100m));

            if (sentido is null)
                Assert.Empty(avisos);
            else
                Assert.Contains(sentido, Assert.Single(avisos));
        }

        [Fact]
        public void ConsumoForaDoPadrao_ComPoucoHistorico_NaoDeveAvisar()
            => Assert.Empty(AvisosDoUltimo(Historico(4), Ponto(9, 45, 102_400, 200m)));

        [Fact]
        public void ConsumoForaDoPadrao_UsaSoOsUltimosTrechos()
        {
            var antigos = Enumerable.Range(0, 20).Select(i => Ponto(100 + i, i, 50_000 + i * 200));
            var recentes = Enumerable.Range(1, 10).Select(i => Ponto(200 + i, 20 + i, 53_800 + i * 500));

            Assert.Empty(AvisosDoUltimo([.. antigos, .. recentes], Ponto(9, 40, 59_300)));
        }

        [Fact]
        public void VeiculosDiferentes_NaoSeMisturam()
        {
            var outro = Ponto(9, 100, 5_000) with { VeiculoId = 2 };

            Assert.Empty(RegrasDeConsumo.Avaliar([.. Historico(6), outro]));
        }

        [Fact]
        public void MesmoOdometro_NaoTemTrechoNemDividePorZero()
            => Assert.Empty(AvisosDoUltimo(Historico(6), Ponto(9, 42, 103_000, 10m)));
    }
}
