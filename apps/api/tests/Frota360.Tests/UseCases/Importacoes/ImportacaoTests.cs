using Frota360.Application.DTOs.Importacao.Request;
using Frota360.Application.DTOs.Importacao.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Importacoes;
using Frota360.Application.UseCases.Importacoes.Commands.ImportarPlanilha;
using Frota360.Application.UseCases.Importacoes.Queries.ConferirPlanilha;
using Frota360.Application.UseCases.Importacoes.Validator;
using Frota360.Application.UseCases.Veiculos.Validator;
using Frota360.Application.Validators.Convite;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Frota360.Tests.UseCases.Importacoes
{
    public class ImportacaoTests
    {
        private readonly ILeitorDePlanilha _leitor = Substitute.For<ILeitorDePlanilha>();
        private readonly IVeiculoRepository _veiculos = Substitute.For<IVeiculoRepository>();
        private readonly IManutencaoRepository _manutencoes = Substitute.For<IManutencaoRepository>();
        private readonly ITipoManutencaoRepository _tipos = Substitute.For<ITipoManutencaoRepository>();
        private readonly ICategoriaVeiculoRepository _categorias = Substitute.For<ICategoriaVeiculoRepository>();
        private readonly IUsuarioRepository _usuarios = Substitute.For<IUsuarioRepository>();
        private readonly IConviteRepository _convites = Substitute.For<IConviteRepository>();
        private readonly IConviteService _conviteService = Substitute.For<IConviteService>();
        private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
        private readonly IAuditoriaService _auditoria = Substitute.For<IAuditoriaService>();
        private readonly List<AbaLida> _abas = [];
        private bool _desde1904;

        private static readonly Veiculo Cadastrado = new() { Id = 7, EmpresaId = 1, Placa = "ABC1D23", Quilometragem = 50_000 };
        private static readonly string Futuro = DateTime.Now.AddMonths(2).ToString("dd/MM/yyyy");

        public ImportacaoTests()
        {
            _currentUser.EmpresaId.Returns(1);
            _currentUser.UsuarioId.Returns(10);
            _currentUser.Role.Returns(Roles.Admin);
            _leitor.Ler(Arg.Any<byte[]>(), Arg.Any<IReadOnlyCollection<string>>(), LayoutDaPlanilha.LimiteDeLinhas)
                .Returns(_ => new PlanilhaLida(_abas, _desde1904));
            _veiculos.GetAllAsync(1).Returns([Cadastrado, new Veiculo { Id = 8, Placa = "OLD1234", Ativo = false }]);
            _tipos.GetAllAsync(1).Returns(
            [
                new TipoManutencao { Id = 3, Nome = "Troca de óleo", IntervaloKm = 10_000 },
                new TipoManutencao { Id = 4, Nome = "Antigo", Ativo = false },
                new TipoManutencao { Id = 5, Nome = "Revisão" }
            ]);
            _manutencoes.ListarDosVeiculosAsync(1, Arg.Any<IReadOnlyCollection<int>>()).Returns([]);
            _convites.GetAllAsync(1).Returns([]);
            _categorias.GetAllAsync(1).Returns(
            [
                new CategoriaVeiculo { Id = 2, Nome = "Picape e utilitário leve" },
                new CategoriaVeiculo { Id = 9, Nome = "Reboque", Ativo = false }
            ]);
        }

        private AnalisadorDaImportacao Analisador() => new(_leitor, _veiculos, _manutencoes, _tipos, _categorias, _usuarios, _convites,
            new CreateVeiculoValidator(), new CriarConviteValidator(), _currentUser);

        private Task<ImportacaoConferidaResponse> Conferir()
            => new ConferirPlanilhaHandler(Analisador(), NullLogger<ConferirPlanilhaHandler>.Instance)
                .HandleAsync(new ConferirPlanilhaQuery(new ImportarPlanilhaRequest()));

        private Task<ImportacaoConcluidaResponse> Importar()
            => new ImportarPlanilhaHandler(Analisador(), _manutencoes, _veiculos, _conviteService, _currentUser, _auditoria,
                NullLogger<ImportarPlanilhaHandler>.Instance).HandleAsync(new ImportarPlanilhaCommand(new ImportarPlanilhaRequest()));

        private static CelulaLida Celula(object valor) => valor switch
        {
            CelulaLida pronta => pronta,
            string texto => new CelulaLida(texto),
            _ => new CelulaLida(Convert.ToString(valor, System.Globalization.CultureInfo.InvariantCulture)!, Numerica: true)
        };

        /// <summary>Os valores seguem a ordem das colunas do modelo; nulo é célula vazia.</summary>
        private void Aba(string nome, params object?[][] linhas)
        {
            var titulos = LayoutDaPlanilha.Abas[nome].Select(c => (object?)c.Titulo).ToArray();
            _abas.Add(new AbaLida(nome, [.. linhas.Prepend(titulos).Select((valores, i) => new LinhaLida(i + 1,
                valores.Select((v, c) => (Coluna: c + 1, Valor: v)).Where(x => x.Valor is not null)
                    .ToDictionary(x => x.Coluna, x => Celula(x.Valor!))))]));
        }

        private static object? ComoNoExcel(string? digitado) => int.TryParse(digitado, out var numero) ? numero : digitado;

        private async Task<LinhaConferidaResponse> ConferirUma()
            => Assert.Single(Assert.Single((await Conferir()).Abas).Linhas);

        private async Task DeveErrar(string trecho)
        {
            var linha = await ConferirUma();
            Assert.Equal("Erro", linha.Situacao);
            Assert.Contains(linha.Mensagens, m => m.Contains(trecho));
        }

        [Theory]
        [InlineData("Trator", "não existe")]
        [InlineData("reboque", "está inativa")]
        public async Task Conferir_CategoriaDesconhecidaOuInativa_DeveErrar(string categoria, string trecho)
        {
            Aba(LayoutDaPlanilha.Veiculos, ["XYZ9K87", "Strada", "Fiat", 52_000, null, categoria]);
            await DeveErrar(trecho);
        }

        [Fact]
        public async Task Importar_DeveGravarVeiculosEManutencoesJuntosNaEmpresaDoToken()
        {
            var rastreado = new Veiculo { Id = 7, EmpresaId = 1, Placa = "ABC1D23", Quilometragem = 50_000 };
            _veiculos.ListarPorIdsAsync(1, Arg.Is<IReadOnlyCollection<int>>(ids => ids.Single() == 7)).Returns([rastreado]);
            Aba(LayoutDaPlanilha.Veiculos,
                ["xyz-9k87", "Strada", "Fiat", 52_000, 55, "PICAPE E UTILITARIO LEVE", 2022],
                ["ABC1D23", "Já existe", "X", 1, null]);
            Aba(LayoutDaPlanilha.ManutencoesFeitas,
                ["XYZ9K87", "TROCA DE OLEO", "51.000", 46_000, "R$ 1.350,50", "nota 12"],
                ["ABC1D23", "Revisão", 60_000, "23/11/2026", null, null]);
            Aba(LayoutDaPlanilha.ManutencoesAFazer, ["XYZ9K87", "Troca de óleo", 61_000, Futuro, null]);

            IReadOnlyCollection<Veiculo>? veiculos = null;
            IReadOnlyCollection<Manutencao>? manutencoes = null;
            await _manutencoes.GravarImportacaoAsync(Arg.Do<IReadOnlyCollection<Veiculo>>(v => veiculos = v), Arg.Do<IReadOnlyCollection<Manutencao>>(m => manutencoes = m));

            var resultado = await Importar();

            Assert.Equal((1, 3), (resultado.Veiculos, resultado.Manutencoes));
            var novo = Assert.Single(veiculos!);
            Assert.Equal(2022, novo.Ano);
            Assert.Equal((1, "XYZ9K87", 52_000, 55, 2), (novo.EmpresaId, novo.Placa, novo.Quilometragem, novo.CapacidadeTanque, novo.CategoriaVeiculoId));

            var lista = manutencoes!.ToList();
            Assert.All(lista, m => Assert.Equal(1, m.EmpresaId));
            Assert.Same(novo, lista[0].Veiculo);
            Assert.Equal((3, 51_000, new DateTime(2025, 12, 9), 1_350.50m, "nota 12"),
                (lista[0].TipoManutencaoId, lista[0].QuilometragemRealizada, lista[0].DataRealizacao, lista[0].Custo, lista[0].Observacao));
            Assert.Equal((7, null, StatusManutencao.Realizada), (lista[1].VeiculoId, lista[1].Veiculo, lista[1].Status));
            Assert.Equal((61_000, StatusManutencao.Pendente), (lista[2].QuilometragemPrevista, lista[2].Status));
            Assert.Equal(60_000, rastreado.Quilometragem);

            await _auditoria.Received(1).RegistrarVariosAsync(Arg.Is<IReadOnlyCollection<RegistroDeAuditoria>>(r => r.Count == 5));
        }

        [Fact]
        public async Task Importar_ComUmaLinhaErrada_NaoDeveGravarNemConvidar()
        {
            Aba(LayoutDaPlanilha.Veiculos, ["XYZ9K87", "Strada", "Fiat", 1, null], ["invalida", "Strada", "Fiat", 1, null]);
            Aba(LayoutDaPlanilha.Motoristas, ["Ana", "ana@x.com"]);

            Assert.False((await Conferir()).PodeImportar);
            await Assert.ThrowsAsync<InvalidOperationException>(Importar);

            await _manutencoes.DidNotReceiveWithAnyArgs().GravarImportacaoAsync(default!, default!);
            Assert.Empty(_conviteService.ReceivedCalls());
        }

        [Fact]
        public async Task Conferir_NaoDeveGravarNada()
        {
            Aba(LayoutDaPlanilha.Veiculos, ["XYZ9K87", "Strada", "Fiat", 1, null]);
            Aba(LayoutDaPlanilha.Motoristas, ["Ana", "ana@x.com"]);

            Assert.True((await Conferir()).PodeImportar);

            await _manutencoes.DidNotReceiveWithAnyArgs().GravarImportacaoAsync(default!, default!);
            Assert.Empty(_conviteService.ReceivedCalls());
        }

        [Fact]
        public async Task Importar_SemNadaNovo_DeveAvisar()
        {
            Aba(LayoutDaPlanilha.Veiculos, ["ABC1D23", "Strada", "Fiat", 1, null]);
            Assert.Equal("Ignorada", (await ConferirUma()).Situacao);
            Assert.Contains("nada novo", (await Assert.ThrowsAsync<InvalidOperationException>(Importar)).Message);
        }

        [Theory]
        [InlineData(null, "Strada", "Fiat", 1, "Preencha a coluna Placa")]
        [InlineData("XYZ9K87", null, "Fiat", 1, "Preencha a coluna Nome")]
        [InlineData("XYZ9K8", "Strada", "Fiat", 1, "Placa inválida")]
        [InlineData("XYZ9K87", "Strada", "Fiat", "mil", "\"mil\" não é um número inteiro")]
        [InlineData("XYZ9K87", "Strada", "Fiat", 10.5, "não é um número inteiro")]
        [InlineData("XYZ9K87", "Strada", "Fiat", -1, "não é um número inteiro")]
        [InlineData("XYZ9K87", "Strada", "Fiat", 9_000_000, "quilometragem parece inválida")]
        public async Task Veiculo_ComDadoInvalido_DeveApontarOErro(string? placa, string? nome, string marca, object km, string erro)
        {
            Aba(LayoutDaPlanilha.Veiculos, [placa, nome, marca, km, null]);
            await DeveErrar(erro);
        }

        [Fact]
        public async Task Formula_DeveSerRecusada()
        {
            Aba(LayoutDaPlanilha.Veiculos, ["XYZ9K87", new CelulaLida("Strada", Formula: true), "Fiat", 1, null]);
            await DeveErrar("tem uma fórmula");
        }

        [Fact]
        public async Task PlacaRepetidaNaPlanilha_DeveDizerALinha()
        {
            Aba(LayoutDaPlanilha.Veiculos, ["XYZ9K87", "A", "Fiat", 1, null], ["xyz 9k87", "B", "Fiat", 1, null]);
            var linhas = (await Conferir()).Abas[0].Linhas;
            Assert.Equal(["Nova", "Erro"], linhas.Select(l => l.Situacao));
            Assert.Contains("linha 2", Assert.Single(linhas[1].Mensagens));
        }

        public static TheoryData<string, string, int?, string, string?, string> FeitasInvalidas => new()
        {
            { "ZZZ9Z99", "Revisão", 1, "01/12/2026", null, "não está cadastrado" },
            { "OLD1234", "Revisão", 1, "01/12/2026", null, "está inativo" },
            { "ABC1D23", "Não existe", 1, "01/12/2026", null, "tipo de manutenção não existe" },
            { "ABC1D23", "Antigo", 1, "01/12/2026", null, "está inativo" },
            { "ABC1D23", "Revisão", null, "01/12/2026", null, "Preencha a coluna Quilometragem" },
            { "ABC1D23", "Revisão", 1, "31/02/2026", null, "não é uma data" },
            { "ABC1D23", "Revisão", 1, "9999999", null, "não é uma data" },
            { "ABC1D23", "Revisão", 1, Futuro, null, "futuro" },
            { "ABC1D23", "Revisão", 1, "01/01/1900", null, "parece inválida" },
            { "ABC1D23", "Revisão", 1, "01/12/2026", "caro", "não é um valor" },
            { "ABC1D23", "Revisão", 1, "01/12/2026", "-5", "custo parece inválido" }
        };

        [Theory]
        [MemberData(nameof(FeitasInvalidas))]
        public async Task ManutencaoFeita_ComDadoInvalido_DeveApontarOErro(string placa, string tipo, int? km, string data, string? custo, string erro)
        {
            Aba(LayoutDaPlanilha.ManutencoesFeitas, [placa, tipo, km, ComoNoExcel(data), ComoNoExcel(custo), null]);
            await DeveErrar(erro);
        }

        [Theory]
        [InlineData("Troca de óleo", null, true, "vence por quilometragem")]
        [InlineData("Revisão", null, false, "Informe a quilometragem prevista")]
        public async Task ManutencaoAFazer_DeveSeguirOVencimentoDoTipo(string tipo, object? km, bool comPrazo, string erro)
        {
            Aba(LayoutDaPlanilha.ManutencoesAFazer, ["ABC1D23", tipo, km, comPrazo ? Futuro : null, null]);
            await DeveErrar(erro);
        }

        [Fact]
        public async Task ManutencaoAFazer_ComPrazoVencido_DeveRecusar()
        {
            Aba(LayoutDaPlanilha.ManutencoesAFazer, ["ABC1D23", "Revisão", 60_000, "01/01/2026", null]);
            await DeveErrar("passado");
        }

        [Fact]
        public async Task Manutencao_JaCadastradaEIgnorada_ERepetidaNaPlanilhaEErro()
        {
            _manutencoes.ListarDosVeiculosAsync(1, Arg.Is<IReadOnlyCollection<int>>(ids => ids.Single() == 7)).Returns(
            [
                new Manutencao { VeiculoId = 7, TipoManutencaoId = 5, Status = StatusManutencao.Realizada, QuilometragemRealizada = 40_000, DataRealizacao = new DateTime(2026, 5, 2, 9, 0, 0) },
                new Manutencao { VeiculoId = 7, TipoManutencaoId = 5, Status = StatusManutencao.Pendente, QuilometragemPrevista = 60_000 }
            ]);
            Aba(LayoutDaPlanilha.ManutencoesFeitas,
                ["ABC1D23", "Revisão", 40_000, "02/05/2026", null, null],
                ["ABC1D23", "Revisão", 45_000, "02/08/2026", null, null],
                ["ABC1D23", "Revisão", 45_000, "02/08/2026", null, null]);
            Aba(LayoutDaPlanilha.ManutencoesAFazer, ["ABC1D23", "Revisão", 60_000, null, null]);

            var abas = (await Conferir()).Abas;

            Assert.Equal(["Ignorada", "Nova", "Erro"], abas[0].Linhas.Select(l => l.Situacao));
            Assert.Equal("Ignorada", abas[1].Linhas[0].Situacao);
        }

        [Fact]
        public async Task ManutencaoAcimaDoOdometro_DeveAvisarQueEleVaiAvancar()
        {
            Aba(LayoutDaPlanilha.ManutencoesFeitas, ["ABC1D23", "Revisão", 60_000, "01/12/2026", null, null]);
            var linha = await ConferirUma();
            Assert.Equal("Nova", linha.Situacao);
            Assert.Contains("de 50000 para 60000 km", Assert.Single(linha.Mensagens));
        }

        [Fact]
        public async Task DatasDesde1904_DevemSerCorrigidas()
        {
            _desde1904 = true;
            Aba(LayoutDaPlanilha.ManutencoesFeitas, ["ABC1D23", "Revisão", 1, 46_000 - 1_462, null, null]);
            var analise = await Analisador().AnalisarAsync([]);
            Assert.Equal(new DateTime(2025, 12, 9), analise.Manutencoes[0].Manutencao.DataRealizacao);
        }

        [Fact]
        public async Task Motoristas_DeveIgnorarQuemJaTemContaOuConvite()
        {
            _usuarios.ExisteEmailAsync("conta@x.com").Returns(true);
            _convites.GetAllAsync(1).Returns(
            [
                new Convite { Email = "convidado@x.com", ExpiraEm = DateTime.Now.AddDays(1) },
                new Convite { Email = "expirado@x.com", ExpiraEm = DateTime.Now.AddDays(-1) }
            ]);
            Aba(LayoutDaPlanilha.Motoristas, ["A", "CONTA@x.com"], ["B", "convidado@x.com"], ["C", "expirado@x.com"], ["D", "ruim"], ["E", "expirado@x.com"]);

            Assert.Equal(["Ignorada", "Ignorada", "Nova", "Erro", "Erro"], (await Conferir()).Abas[0].Linhas.Select(l => l.Situacao));
        }

        [Fact]
        public async Task Motoristas_ParaSupervisor_NaoDevemSerConvidadosNemConsultados()
        {
            _currentUser.Role.Returns(Roles.Supervisor);
            Aba(LayoutDaPlanilha.Veiculos, ["XYZ9K87", "Strada", "Fiat", 1, null]);
            Aba(LayoutDaPlanilha.Motoristas, ["Ana", "ana@x.com"]);

            Assert.Equal(1, (await Importar()).Veiculos);

            Assert.Empty(_conviteService.ReceivedCalls());
            Assert.Empty(_usuarios.ReceivedCalls());
        }

        [Fact]
        public async Task Motoristas_AcimaDoLimite_DeveRecusar()
        {
            Aba(LayoutDaPlanilha.Motoristas, [.. Enumerable.Range(0, 51).Select(i => new object?[] { "Ana", $"a{i}@x.com" })]);
            await Assert.ThrowsAsync<PlanilhaInvalidaException>(Conferir);
        }

        [Fact]
        public async Task Convites_FalhaDeUm_NaoDeveImpedirOsOutros()
        {
            _conviteService.CriarParaEmpresaAsync(1, 10, "b@x.com", Roles.Motorista, "B").ThrowsAsync(new EmailRecusadoException());
            Aba(LayoutDaPlanilha.Motoristas, ["A", "a@x.com"], ["B", "b@x.com"], ["C", "c@x.com"]);

            var resultado = await Importar();

            Assert.Equal(2, resultado.ConvitesEnviados);
            Assert.Equal((3, "b@x.com"), (resultado.ConvitesNaoEnviados[0].Linha, resultado.ConvitesNaoEnviados[0].Email));
            await _conviteService.Received(1).CriarParaEmpresaAsync(1, 10, "c@x.com", Roles.Motorista, "C");
        }

        [Fact]
        public async Task Convites_ComOEnvioForaDoAr_DeveParardeTentar()
        {
            _conviteService.CriarParaEmpresaAsync(default, default, default!, default!, default).ReturnsForAnyArgs<Frota360.Application.DTOs.Convite.Response.ConviteCriadoResponse>(_ => throw new HttpRequestException());
            Aba(LayoutDaPlanilha.Motoristas, [.. Enumerable.Range(0, 6).Select(i => new object?[] { "Ana", $"a{i}@x.com" })]);

            Assert.Equal(6, (await Importar()).ConvitesNaoEnviados.Count);
            Assert.Equal(3, _conviteService.ReceivedCalls().Count());
        }

        [Fact]
        public async Task PlanilhaForaDoModelo_DeveExplicar()
        {
            Assert.Contains("Nenhuma aba", (await Assert.ThrowsAsync<PlanilhaInvalidaException>(Conferir)).Message);

            _abas.Add(new AbaLida(LayoutDaPlanilha.Veiculos, [new LinhaLida(1, new Dictionary<int, CelulaLida> { [1] = new("placa") })]));
            Assert.Contains("sem a coluna \"Nome\"", (await Assert.ThrowsAsync<PlanilhaInvalidaException>(Conferir)).Message);
        }

        [Fact]
        public void Validator_DeveOlharOConteudoENaoAExtensao()
        {
            bool Aceita(byte[] arquivo) => new ImportarPlanilhaValidator().Validate(new ImportarPlanilhaRequest { Arquivo = arquivo }).IsValid;
            byte[] zip = [0x50, 0x4B, 0x03, 0x04];

            Assert.True(Aceita([.. zip, 1]));
            Assert.False(Aceita([]));
            Assert.False(Aceita([0x4D, 0x5A, 0x90, 0x00]));
            Assert.False(Aceita([.. zip, .. new byte[LayoutDaPlanilha.TamanhoMaximo]]));
        }
    }
}
