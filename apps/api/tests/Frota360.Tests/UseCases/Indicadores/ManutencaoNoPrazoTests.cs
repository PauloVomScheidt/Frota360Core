using Frota360.Application.DTOs.Indicador.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Indicadores;
using Frota360.Application.UseCases.Indicadores.Queries.GetManutencaoNoPrazo;
using Frota360.Application.UseCases.Indicadores.Validator;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Frota360.Tests.UseCases.Indicadores
{
    /// <summary>RN32.</summary>
    public class ManutencaoNoPrazoTests
    {
        private static readonly DateTime De = new(2026, 11, 1);
        private static readonly DateTime Ate = new(2026, 11, 30);

        private static Manutencao Feita(int? kmPrevisto, int km, DateTime? prazo, DateTime em) => new()
        {
            Id = 1, VeiculoId = 1, Status = StatusManutencao.Realizada, DataInclusao = De.AddMonths(-2), Veiculo = new Veiculo { Id = 1 },
            QuilometragemPrevista = kmPrevisto, QuilometragemRealizada = km, DataPrevista = prazo, DataRealizacao = em
        };

        private static Manutencao Pendente(int? kmPrevisto, DateTime? prazo = null, bool ativo = true) => new()
        {
            Id = 2, VeiculoId = 1, DataInclusao = De.AddMonths(-2), Veiculo = new Veiculo { Id = 1, Ativo = ativo },
            QuilometragemPrevista = kmPrevisto, DataPrevista = prazo
        };

        private static SituacaoNoPrazo? Situacao(Manutencao m, int? km = 1_000)
            => ManutencaoNoPrazo.Medir([m], De, Ate, km is int lido ? new Dictionary<int, int> { [1] = lido } : []).SingleOrDefault()?.Situacao;

        [Theory]
        [InlineData(1_000, 1_000, null, SituacaoNoPrazo.NoPrazo)]
        [InlineData(1_000, 1_001, null, SituacaoNoPrazo.ForaDoPrazo)]
        [InlineData(null, 9_999, 15, SituacaoNoPrazo.NoPrazo)]
        [InlineData(null, 9_999, 14, SituacaoNoPrazo.ForaDoPrazo)]
        [InlineData(1_000, 900, 14, SituacaoNoPrazo.ForaDoPrazo)]
        [InlineData(1_000, 1_001, 20, SituacaoNoPrazo.ForaDoPrazo)]
        public void Feita_PrecisaRespeitarKmEData(int? previsto, int km, int? diaDoPrazo, SituacaoNoPrazo esperada)
            => Assert.Equal(esperada, Situacao(Feita(previsto, km, diaDoPrazo is int d ? De.AddDays(d - 1) : null, De.AddDays(14).AddHours(18))));

        [Fact]
        public void Feita_NoUltimoDiaDoMes_Conta_EForaDoMesNao()
        {
            Assert.Equal(SituacaoNoPrazo.NoPrazo, Situacao(Feita(2_000, 1_000, null, Ate.AddHours(23))));
            Assert.Null(Situacao(Feita(2_000, 1_000, null, De.AddMinutes(-1))));
        }

        [Fact]
        public void SemPrevisao_ECancelada_FicamForaDaConta()
        {
            var cancelada = Pendente(500);
            cancelada.Status = StatusManutencao.Cancelada;

            Assert.Null(Situacao(Feita(null, 1_000, null, De)));
            Assert.Null(Situacao(cancelada));
        }

        [Theory]
        [InlineData(1_000, true)]
        [InlineData(1_001, false)]
        public void Pendente_ContaAPartirDoKmPrevisto(int previsto, bool atrasada)
            => Assert.Equal(atrasada ? SituacaoNoPrazo.Atrasada : null, Situacao(Pendente(previsto)));

        [Fact]
        public void Pendente_ContaPelaData_MesmoSemLeituraDeOdometro()
        {
            Assert.Equal(SituacaoNoPrazo.Atrasada, Situacao(Pendente(null, Ate), km: null));
            Assert.Null(Situacao(Pendente(null, Ate.AddDays(1)), km: null));
            Assert.Null(Situacao(Pendente(1_000), km: null));
        }

        [Fact]
        public void Pendente_DeVeiculoInativo_OuAgendadaDepois_NaoConta()
        {
            var depois = Pendente(500);
            depois.DataInclusao = Ate.AddDays(1);

            Assert.Null(Situacao(Pendente(500, ativo: false)));
            Assert.Null(Situacao(depois));
        }

        [Fact]
        public void FeitaNoMesSeguinte_EstavaAtrasadaNesteMes()
            => Assert.Equal(SituacaoNoPrazo.Atrasada, Situacao(Feita(900, 1_200, null, Ate.AddDays(3))));

        [Fact]
        public void Percentual_SemRegistro_ENulo_ENaoZero()
        {
            Assert.Null(ManutencaoNoPrazo.Percentual([]));

            var medidas = ManutencaoNoPrazo.Medir(
                [Feita(2_000, 1_000, null, De), Feita(2_000, 1_000, null, De), Pendente(500)], De, Ate, new Dictionary<int, int> { [1] = 1_000 });
            Assert.Equal(66.7m, ManutencaoNoPrazo.Percentual(medidas));
        }

        private readonly IManutencaoRepository _manutencoes = Substitute.For<IManutencaoRepository>();
        private readonly IVeiculoRepository _veiculos = Substitute.For<IVeiculoRepository>();
        private readonly IEmpresaRepository _empresas = Substitute.For<IEmpresaRepository>();
        private readonly ICurrentUserService _usuario = Substitute.For<ICurrentUserService>();

        public ManutencaoNoPrazoTests()
        {
            _usuario.EmpresaId.Returns(7);
            _empresas.GetByIdAsync(7).Returns(new Empresa { Id = 7, Metas = new() { ManutencaoNoPrazo = 85 } });
        }

        [Fact]
        public async Task Consulta_NoMesCorrente_UsaOOdometroAtual_ENoAnteriorOHistorico()
        {
            var hoje = DateTime.Now.Date;
            var inicio = new DateTime(hoje.Year, hoje.Month, 1);
            var pendente = Pendente(1_000);
            pendente.DataInclusao = inicio.AddMonths(-3);
            var feita = Feita(2_000, 900, null, inicio.AddDays(-5));
            _manutencoes.ListarParaIndicadorAsync(7, inicio.AddMonths(-1)).Returns([pendente, feita]);
            _veiculos.GetAllAsync(7).Returns([new Veiculo { Id = 1, Quilometragem = 1_100 }]);
            _veiculos.ListarOdometrosAteAsync(7, inicio.AddDays(-1)).Returns(new Dictionary<int, int> { [1] = 950 });

            var resposta = await new GetManutencaoNoPrazoHandler(_manutencoes, _veiculos, _empresas, _usuario)
                .HandleAsync(new GetManutencaoNoPrazoQuery(new ConsultarIndicadorRequest()));

            Assert.Equal((hoje.Year, hoje.Month, 85), (resposta.Ano, resposta.Mes, resposta.Meta));
            Assert.Equal((0, 1, 0m, 100m), (resposta.NoPrazo, resposta.Total, resposta.Percentual, resposta.PercentualMesAnterior));
            var medida = Assert.Single(resposta.Manutencoes);
            Assert.Equal(("Atrasada", 1_100), (medida.Situacao, medida.Quilometragem));
        }

        [Fact]
        public void MesValidator_RecusaFuturoEPelaMetade()
        {
            static bool Valido(int? ano, int? mes) => new ConsultarIndicadorValidator().Validate(new ConsultarIndicadorRequest { Ano = ano, Mes = mes }).IsValid;
            var (hoje, seguinte) = (DateTime.Now, DateTime.Now.AddMonths(1));

            Assert.True(Valido(null, null));
            Assert.True(Valido(hoje.Year, hoje.Month));
            Assert.False(Valido(seguinte.Year, seguinte.Month));
            Assert.False(Valido(2026, null));
            Assert.False(Valido(2026, 13));
        }
    }
}
