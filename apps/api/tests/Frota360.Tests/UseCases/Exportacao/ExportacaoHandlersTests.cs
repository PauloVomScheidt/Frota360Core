using Frota360.Application.Common;
using Frota360.Application.DTOs.Abastecimento.Request;
using Frota360.Application.DTOs.Custo.Request;
using Frota360.Application.DTOs.Despesa.Request;
using Frota360.Application.DTOs.Manutencao.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Abastecimentos.Queries.ExportarAbastecimentos;
using Frota360.Application.UseCases.Custos.Queries.ExportarCustos;
using Frota360.Application.UseCases.Despesas.Queries.ExportarDespesas;
using Frota360.Application.UseCases.Manutencoes.Queries.ExportarManutencoes;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;
using Frota360.Domain.ReadModels;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Frota360.Tests.UseCases.Exportacao
{
    public class ExportacaoHandlersTests
    {
        /// <summary>Guarda a planilha como texto: o .xlsx de verdade é testado com o gerador.</summary>
        private sealed class GeradorFalso : IGeradorDePlanilha
        {
            public byte[] Gerar(IReadOnlyList<AbaDePlanilha> abas) => throw new NotSupportedException();

            public string[] Titulos { get; private set; } = [];
            public List<object?[]> Linhas { get; } = [];

            public byte[] Gerar<T>(string aba, IReadOnlyList<ColunaPlanilha<T>> colunas, IReadOnlyCollection<T> linhas)
            {
                Titulos = [.. colunas.Select(c => c.Titulo)];
                Linhas.AddRange(linhas.Select(l => colunas.Select(c => c.Valor(l)).ToArray()));
                return [1];
            }

            public object? Celula(int linha, string titulo) => Linhas[linha][Array.IndexOf(Titulos, titulo)];
        }

        private const int Limite = RegrasDeExportacao.LimiteDeLinhas;
        private static readonly Veiculo Truck = new() { Id = 3, Placa = "ABC1D23", NomeVeiculo = "Truck", Quilometragem = 50_000 };

        private readonly GeradorFalso _gerador = new();
        private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
        private readonly IDespesaRepository _despesas = Substitute.For<IDespesaRepository>();
        private readonly IAbastecimentoRepository _abastecimentos = Substitute.For<IAbastecimentoRepository>();
        private readonly ICustoRepository _custos = Substitute.For<ICustoRepository>();
        private readonly IManutencaoRepository _manutencoes = Substitute.For<IManutencaoRepository>();

        public ExportacaoHandlersTests()
        {
            _currentUser.EmpresaId.Returns(1);
            _currentUser.Role.Returns(Roles.Operador);
        }

        private ExportarDespesasHandler Despesas() =>
            new(_despesas, _gerador, _currentUser, NullLogger<ExportarDespesasHandler>.Instance);

        private ExportarManutencoesHandler Manutencoes() =>
            new(_manutencoes, _gerador, _currentUser, NullLogger<ExportarManutencoesHandler>.Instance);

        [Fact]
        public async Task Despesas_DeveLevarOsFiltrosDaTelaEIgnorarAPaginacao()
        {
            _despesas.ConsultarAsync(1, Arg.Any<FiltroDespesa>()).Returns(
                ([new Despesa { Veiculo = Truck, Tipo = new TipoDespesa { Nome = "IPVA" }, Valor = 900m }], 1));

            var arquivo = await Despesas().HandleAsync(new ExportarDespesasQuery(
                new ConsultarDespesasRequest { Pagina = 4, TamanhoPagina = 15, VeiculoId = 3, TipoDespesaId = 8 }));

            await _despesas.Received(1).ConsultarAsync(1,
                Arg.Is<FiltroDespesa>(f => f.Pagina == 1 && f.TamanhoPagina == Limite && f.VeiculoId == 3 && f.TipoDespesaId == 8));
            Assert.Matches(@"^despesas-\d{4}-\d{2}-\d{2}\.xlsx$", arquivo.Nome);
            Assert.Equal("ABC1D23", _gerador.Celula(0, "Placa"));
            Assert.Equal("IPVA", _gerador.Celula(0, "Tipo"));
            Assert.Equal(900m, _gerador.Celula(0, "Valor"));
        }

        [Fact]
        public async Task AcimaDoLimite_DeveRecusarSemGerarArquivo()
        {
            _despesas.ConsultarAsync(1, Arg.Any<FiltroDespesa>()).Returns(([], Limite + 1));

            var erro = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                Despesas().HandleAsync(new ExportarDespesasQuery(new ConsultarDespesasRequest())));

            Assert.Contains("10.001", erro.Message);
            Assert.Contains("período menor", erro.Message);
            Assert.Empty(_gerador.Titulos);
        }

        [Fact]
        public async Task Abastecimentos_DeveEscoparNaEmpresaELevarOsFiltros()
        {
            _abastecimentos.ConsultarAsync(1, Arg.Any<FiltroAbastecimento>()).Returns(
                ([new Abastecimento { Veiculo = Truck, Litros = 48.5m, ValorLitro = 6.399m, Odometro = 50_000 }], 1));
            var handler = new ExportarAbastecimentosHandler(_abastecimentos, _gerador, _currentUser,
                NullLogger<ExportarAbastecimentosHandler>.Instance);

            await handler.HandleAsync(new ExportarAbastecimentosQuery(new ConsultarAbastecimentosRequest { MotoristaId = 7 }));

            await _abastecimentos.Received(1).ConsultarAsync(1,
                Arg.Is<FiltroAbastecimento>(f => f.Pagina == 1 && f.TamanhoPagina == Limite && f.MotoristaId == 7));
            Assert.Equal(48.5m, _gerador.Celula(0, "Litros"));
            Assert.Equal(6.399m, _gerador.Celula(0, "Valor do litro (R$)"));
        }

        [Fact]
        public async Task Custos_DeveLevarAOrigemEEscreveLaComAcento()
        {
            _custos.ConsultarAsync(1, Arg.Any<FiltroCusto>(), 1, Limite).Returns(
                ([new LancamentoCusto(OrigemCusto.Manutencao, 5, new DateTime(2026, 12, 1), 3, "Truck", "ABC1D23",
                    null, null, "Troca de óleo", 380m, null)], 1));
            var handler = new ExportarCustosHandler(_custos, _gerador, _currentUser, NullLogger<ExportarCustosHandler>.Instance);

            await handler.HandleAsync(new ExportarCustosQuery(new ConsultarCustosRequest { Origem = "Manutencao" }));

            await _custos.Received(1).ConsultarAsync(1, Arg.Is<FiltroCusto>(f => f.Origem == OrigemCusto.Manutencao), 1, Limite);
            Assert.Equal("Manutenção", _gerador.Celula(0, "Origem"));
        }

        private void PrepararManutencoes()
        {
            Manutencao Nova(string tipo, int kmPrevisto, StatusManutencao status = StatusManutencao.Pendente) => new()
            {
                Veiculo = Truck,
                Tipo = new TipoManutencao { Nome = tipo },
                QuilometragemPrevista = kmPrevisto,
                Status = status
            };

            _manutencoes.ConsultarAsync(1, Arg.Any<FiltroManutencao>()).Returns((
            [
                Nova("Concluída", 40_000, StatusManutencao.Realizada),
                Nova("Em dia", 60_000),
                Nova("Vencendo", 50_500),
                Nova("Atrasada", 49_000)
            ], 4));
        }

        [Fact]
        public async Task Manutencoes_DevePorAsPendentesNaFrentePorUrgencia()
        {
            PrepararManutencoes();

            await Manutencoes().HandleAsync(new ExportarManutencoesQuery(new ExportarManutencoesRequest()));

            Assert.Equal(["Atrasada", "Vencendo", "Em dia", "Concluída"],
                Enumerable.Range(0, 4).Select(i => _gerador.Celula(i, "Manutenção")));
            Assert.Equal(["Atrasada", "Vencendo", "Em dia", "Concluída"],
                Enumerable.Range(0, 4).Select(i => _gerador.Celula(i, "Situação")));
        }

        [Fact]
        public async Task Manutencoes_VencendoPeloPrazo_DeveVirAntesDaEmDiaComMenosKm()
        {
            Manutencao Nova(string tipo, int kmPrevisto, DateTime? prazo = null) => new()
            {
                Veiculo = Truck,
                Tipo = new TipoManutencao { Nome = tipo },
                QuilometragemPrevista = kmPrevisto,
                DataPrevista = prazo
            };
            _manutencoes.ConsultarAsync(1, Arg.Any<FiltroManutencao>()).Returns((
                [Nova("Em dia", 50_600), Nova("Prazo amanhã", 58_000, DateTime.Now.Date.AddDays(1))], 2));

            await Manutencoes().HandleAsync(new ExportarManutencoesQuery(new ExportarManutencoesRequest()));

            Assert.Equal("Prazo amanhã", _gerador.Celula(0, "Manutenção"));
            Assert.Equal("Vencendo", _gerador.Celula(0, "Situação"));
        }

        [Fact]
        public async Task Manutencoes_ComSituacao_DeveTrazerSoAAbaDaTela()
        {
            PrepararManutencoes();

            await Manutencoes().HandleAsync(new ExportarManutencoesQuery(
                new ExportarManutencoesRequest { Status = StatusManutencao.Pendente, Situacao = SituacaoPendente.Vencendo }));

            Assert.Equal("Vencendo", Assert.Single(_gerador.Linhas)[2]);
        }
    }
}
