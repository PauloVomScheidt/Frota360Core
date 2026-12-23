using Frota360.Application.UseCases.Manutencoes;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;

namespace Frota360.Tests.UseCases.Manutencoes
{
    /// <summary>
    /// "Atrasada" e "km restantes" são derivados na leitura, comparando o previsto com a
    /// quilometragem atual do veículo — não existem como coluna. Estes testes fixam essa regra.
    /// </summary>
    public class ManutencaoMappingsTests
    {
        private static Manutencao Manutencao(int? prevista, int kmVeiculo,
                                             StatusManutencao status = StatusManutencao.Pendente,
                                             DateTime? dataPrevista = null) => new()
        {
            Id = 1,
            QuilometragemPrevista = prevista,
            DataPrevista = dataPrevista,
            Status = status,
            Veiculo = new Veiculo { Id = 1, NomeVeiculo = "Fit", Placa = "ABC1D23", Quilometragem = kmVeiculo },
            Tipo = new TipoManutencao { Id = 1, Nome = "Troca de óleo" }
        };

        [Fact]
        public void QuandoFaltaRodar_NaoEstaAtrasadaEInformaOQueFalta()
        {
            var resposta = Manutencao(prevista: 60_000, kmVeiculo: 52_500).ToResponse();

            Assert.False(resposta.Atrasada);
            Assert.Equal(7_500, resposta.KmRestantes);
            Assert.Equal(52_500, resposta.QuilometragemAtualVeiculo);
        }

        [Fact]
        public void QuandoOVeiculoAtingiuOKmPrevisto_EstaAtrasada()
        {
            var resposta = Manutencao(prevista: 60_000, kmVeiculo: 60_000).ToResponse();

            Assert.True(resposta.Atrasada);
            Assert.Equal(0, resposta.KmRestantes);
        }

        [Fact]
        public void QuandoOVeiculoPassouDoKmPrevisto_KmRestantesFicaNegativo()
        {
            var resposta = Manutencao(prevista: 60_000, kmVeiculo: 63_200).ToResponse();

            Assert.True(resposta.Atrasada);
            Assert.Equal(-3_200, resposta.KmRestantes);
        }

        [Fact]
        public void QuandoADataPrevistaVenceuAntesDoKm_EstaAtrasada()
        {
            // Vence no que vier primeiro: o km ainda não chegou, mas a data já passou.
            var resposta = Manutencao(prevista: 60_000, kmVeiculo: 52_000,
                                      dataPrevista: DateTime.Now.Date.AddDays(-1)).ToResponse();

            Assert.True(resposta.Atrasada);
        }

        [Fact]
        public void QuandoJaRealizada_NaoEstaAtrasadaENaoTemKmRestantes()
        {
            var resposta = Manutencao(prevista: 60_000, kmVeiculo: 80_000, StatusManutencao.Realizada).ToResponse();

            Assert.False(resposta.Atrasada);
            Assert.Null(resposta.KmRestantes);
        }

        [Theory]
        [InlineData(0, SituacaoPendente.Atrasada)]
        [InlineData(1, SituacaoPendente.Vencendo)]
        [InlineData(15, SituacaoPendente.Vencendo)]
        [InlineData(16, SituacaoPendente.EmDia)]
        public void Situacao_ComKmSobrando_DeveSeguirOPrazo(int dias, SituacaoPendente esperada)
        {
            var resposta = Manutencao(prevista: 60_000, kmVeiculo: 50_000,
                                      dataPrevista: DateTime.Now.Date.AddDays(dias)).ToResponse();

            Assert.Equal(dias, resposta.DiasRestantes);
            Assert.Equal(esperada, resposta.Situacao());
        }

        [Theory]
        [InlineData(-1, SituacaoPendente.Atrasada)]
        [InlineData(15, SituacaoPendente.Vencendo)]
        [InlineData(16, SituacaoPendente.EmDia)]
        public void Situacao_SemKmPrevisto_DeveSeguirSoOPrazo(int dias, SituacaoPendente esperada)
        {
            var resposta = Manutencao(prevista: null, kmVeiculo: 50_000,
                                      dataPrevista: DateTime.Now.Date.AddDays(dias)).ToResponse();

            Assert.Null(resposta.KmRestantes);
            Assert.Equal(esperada, resposta.Situacao());
        }

        [Fact]
        public void OrdenarPorUrgencia_DeveIntercalarAQueSoTemPrazo()
        {
            var hoje = DateTime.Now.Date;
            var porKm = Manutencao(prevista: 50_250, kmVeiculo: 50_000).ToResponse();
            var amanha = Manutencao(prevista: null, kmVeiculo: 50_000, dataPrevista: hoje.AddDays(1)).ToResponse();
            var em14Dias = Manutencao(prevista: null, kmVeiculo: 50_000, dataPrevista: hoje.AddDays(14)).ToResponse();

            Assert.Equal([amanha, porKm, em14Dias], new[] { em14Dias, porKm, amanha }.OrdenarPorUrgencia());
        }

        [Fact]
        public void Situacao_ComPrazoLonge_DeveContinuarVencendoPeloKm()
        {
            var resposta = Manutencao(prevista: 50_500, kmVeiculo: 50_000,
                                      dataPrevista: DateTime.Now.Date.AddDays(90)).ToResponse();

            Assert.Equal(SituacaoPendente.Vencendo, resposta.Situacao());
        }

        [Fact]
        public void DiasRestantes_SemPrazoOuJaRealizada_DeveSerNulo()
        {
            Assert.Null(Manutencao(prevista: 60_000, kmVeiculo: 50_000).ToResponse().DiasRestantes);

            var realizada = Manutencao(prevista: 60_000, kmVeiculo: 60_000, StatusManutencao.Realizada,
                                       dataPrevista: DateTime.Now.Date.AddDays(1)).ToResponse();

            Assert.Null(realizada.DiasRestantes);
            Assert.Null(realizada.Situacao());
        }
    }
}
