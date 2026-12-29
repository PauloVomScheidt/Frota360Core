using Frota360.Application.DTOs.Veiculo.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Veiculos.Queries.GetDossieDoVeiculo;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.ReadModels;
using NSubstitute;

namespace Frota360.Tests.UseCases.Veiculos
{
    /// <summary>RN39.</summary>
    public class DossieDoVeiculoTests
    {
        private readonly IVeiculoRepository _veiculos = Substitute.For<IVeiculoRepository>();
        private readonly ICategoriaVeiculoRepository _categorias = Substitute.For<ICategoriaVeiculoRepository>();
        private readonly IManutencaoRepository _manutencoes = Substitute.For<IManutencaoRepository>();
        private readonly IDocumentoRepository _documentos = Substitute.For<IDocumentoRepository>();
        private readonly ICurrentUserService _usuario = Substitute.For<ICurrentUserService>();
        private readonly Veiculo _carro = new()
        {
            Id = 3, EmpresaId = 7, NomeVeiculo = "Strada", MarcaVeiculo = "Fiat", Placa = "ABC1D23", Ano = 2022, Quilometragem = 50_000,
            UltimoMotorista = "João", CategoriaVeiculoId = 2, Ativo = false
        };

        public DossieDoVeiculoTests()
        {
            _usuario.EmpresaId.Returns(7);
            _veiculos.GetByIdAsync(3, 7).Returns(_carro);
            _veiculos.ListarOdometroPorMesAsync(7, 3).Returns([]);
            _categorias.GetByIdAsync(2, 7).Returns(new CategoriaVeiculo { Id = 2, Nome = "Picape" });
            _manutencoes.ListarDosVeiculosAsync(7, Arg.Any<IReadOnlyCollection<int>>()).Returns([]);
            _documentos.ListarAsync(7).Returns([]);
        }

        private Task<DossieDoVeiculoResponse?> Montar(bool interno = false, int id = 3)
            => new GetDossieDoVeiculoHandler(_veiculos, _categorias, _manutencoes, _documentos, _usuario)
                .HandleAsync(new GetDossieDoVeiculoQuery(id, interno));

        private Manutencao Manutencao(int id, StatusManutencao status, int? prevista = null, int dia = 1) => new()
        {
            Id = id, VeiculoId = 3, Veiculo = _carro, Tipo = new TipoManutencao { Nome = $"Tipo {id}" }, Status = status, QuilometragemPrevista = prevista,
            DataRealizacao = status == StatusManutencao.Realizada ? new DateTime(2026, 11, dia) : null, QuilometragemRealizada = 40_000,
            Custo = 350, Observacao = "Levado pelo João"
        };

        [Fact]
        public async Task VeiculoDeOutraEmpresa_DeveSerNulo() => Assert.Null(await Montar(id: 4));

        [Fact]
        public async Task SemRegistros_DeveTrazerSoOCadastro()
        {
            var dossie = (await Montar())!;

            Assert.Equal(("Strada", "Fiat", "ABC1D23", 2022, "Picape", 50_000),
                (dossie.Nome, dossie.Marca, dossie.Placa, dossie.Ano, dossie.Categoria, dossie.Quilometragem));
            Assert.Null(dossie.PrimeiroRegistro);
            Assert.Null(dossie.UltimoRegistro);
            Assert.Empty(dossie.Odometro);
        }

        [Fact]
        public async Task ParaTerceiros_NaoLevaCustoNemObservacao_EAInternaLeva()
        {
            _manutencoes.ListarDosVeiculosAsync(7, Arg.Is<IReadOnlyCollection<int>>(ids => ids.Single() == 3)).Returns(
                [Manutencao(1, StatusManutencao.Realizada, dia: 5), Manutencao(2, StatusManutencao.Realizada, dia: 20), Manutencao(3, StatusManutencao.Cancelada)]);

            var externo = (await Montar())!;
            var interno = (await Montar(interno: true))!;

            Assert.Equal(["Tipo 2", "Tipo 1"], externo.Manutencoes.Select(m => m.Tipo));
            Assert.All(externo.Manutencoes, m => Assert.Equal((null, null), (m.Custo, m.Observacao)));
            Assert.All(interno.Manutencoes, m => Assert.Equal((350m, "Levado pelo João"), (m.Custo, m.Observacao)));
            Assert.DoesNotContain("João", System.Text.Json.JsonSerializer.Serialize(externo));
        }

        [Fact]
        public async Task Atrasadas_AparecemTambemNoVeiculoInativo()
        {
            _manutencoes.ListarDosVeiculosAsync(7, Arg.Any<IReadOnlyCollection<int>>()).Returns(
                [Manutencao(1, StatusManutencao.Pendente, prevista: 49_000), Manutencao(2, StatusManutencao.Pendente, prevista: 60_000)]);

            var atrasada = Assert.Single((await Montar())!.Atrasadas);

            Assert.Equal(new AtrasadaDoDossieResponse("Tipo 1", 49_000, null, "1.000 km em atraso"), atrasada);
        }

        [Fact]
        public async Task Documentos_SoOsDoVeiculo_EVenceNoDiaSeguinteAoVencimento()
        {
            var hoje = DateTime.Now.Date;
            _documentos.ListarAsync(7).Returns(
            [
                new Documento { Tipo = TipoDocumento.Seguro, VeiculoId = 3, DataVencimento = hoje.AddDays(-1) },
                new Documento { Tipo = TipoDocumento.Licenciamento, VeiculoId = 3, DataVencimento = hoje },
                new Documento { Tipo = TipoDocumento.Seguro, VeiculoId = 9, DataVencimento = hoje },
                new Documento { Tipo = TipoDocumento.Cnh, MotoristaId = 1, DataVencimento = hoje }
            ]);

            Assert.Equal([("Seguro", true), ("Licenciamento", false)], (await Montar())!.Documentos.Select(d => (d.Tipo, d.Vencido)));
        }

        [Fact]
        public async Task PeriodoCoberto_VaiDaPrimeiraAUltimaLeitura()
        {
            _veiculos.ListarOdometroPorMesAsync(7, 3).Returns(
                [new OdometroDoMes(2026, 10, 41_000, new(2026, 10, 3), new(2026, 10, 30)), new OdometroDoMes(2026, 12, 50_000, new(2026, 12, 1), new(2026, 12, 20))]);

            var dossie = (await Montar())!;

            Assert.Equal((new DateTime(2026, 10, 3), new DateTime(2026, 12, 20)), (dossie.PrimeiroRegistro, dossie.UltimoRegistro));
            Assert.Equal([new(2026, 10, 41_000), new(2026, 12, 50_000)], dossie.Odometro);
        }
    }
}
