using Frota360.Application.DTOs.Rota.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Rotas;
using Frota360.Application.UseCases.Rotas.Commands.ExplicarIntervalo;
using Frota360.Application.UseCases.Rotas.Queries.GetIntervalosSemRota;
using Frota360.Application.UseCases.Rotas.Validator;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Frota360.Tests.UseCases.Rotas
{
    /// <summary>RN31.</summary>
    public class IntervalosSemRotaTests
    {
        private static readonly DateTime Dia = new(2026, 12, 1, 8, 0, 0);

        private static Veiculo Carro(int km = 1_200, bool ativo = true, int id = 1)
            => new() { Id = id, EmpresaId = 1, Placa = "ABC1D23", NomeVeiculo = "Strada", Quilometragem = km, Ativo = ativo };

        private static PontoDeRota Rota(int id, int de, int? ate, int veiculoId = 1, bool encerrada = true, int? explicado = null)
            => new(id, veiculoId, Dia.AddDays(id), encerrada ? Dia.AddDays(id).AddHours(4) : null, de, ate, explicado, explicado is null ? null : "Oficina");

        private static List<(int? Rota, int De, int Ate)> Achar(Veiculo carro, params PontoDeRota[] rotas)
            => [.. IntervalosSemRota.Calcular(rotas, [carro]).Select(i => (i.Seguinte?.Id, i.KmDe, i.KmAte))];

        [Theory]
        [InlineData(1_110, false)]
        [InlineData(1_111, true)]
        public void EntreRotas_SoContaAcimaDaTolerancia(int kmInicial, bool conta)
            => Assert.Equal(conta ? [(2, 1_100, kmInicial)] : [], Achar(Carro(), Rota(1, 1_000, 1_100), Rota(2, kmInicial, 1_200)));

        [Fact]
        public void OrdemEDoKm_ERotaContidaEmOutraNaoCriaIntervalo()
            => Assert.Empty(Achar(Carro(), Rota(9, 1_000, 1_150), Rota(5, 1_020, 1_050), Rota(2, 1_150, 1_200)));

        [Fact]
        public void PrimeiraRota_NaoTemAnteriorParaComparar()
            => Assert.Empty(Achar(Carro(), Rota(1, 1_000, 1_200)));

        [Fact]
        public void DepoisDaUltimaRota_ContaPeloOdometro()
            => Assert.Equal([(null, 1_100, 1_200)], Achar(Carro(), Rota(1, 1_000, 1_100)));

        [Fact]
        public void DepoisDaUltimaRota_NaoContaEmRotaNemInativo()
        {
            Assert.Empty(Achar(Carro(), Rota(1, 1_000, 1_100), Rota(2, 1_100, null, encerrada: false)));
            Assert.Empty(Achar(Carro(ativo: false), Rota(1, 1_000, 1_100)));
        }

        [Fact]
        public void RotaEncerradaSemKmFinal_NaoGeraContaAdivinhada()
            => Assert.Empty(Achar(Carro(1_500), Rota(1, 1_000, 1_100), Rota(2, 1_100, null), Rota(3, 1_400, 1_500)));

        [Fact]
        public void VeiculosDiferentes_NaoSeMisturam()
            => Assert.Empty(IntervalosSemRota.Calcular([Rota(1, 1_000, 1_100), Rota(2, 5_000, 5_100, veiculoId: 2)], [Carro(1_100), Carro(5_100, id: 2)]));

        [Theory]
        [InlineData(80, "Oficina")]
        [InlineData(79, null)]
        public void Explicacao_SoValeParaOKmQueFoiExplicado(int kmExplicado, string? esperada)
            => Assert.Equal(esperada, Assert.Single(IntervalosSemRota.Calcular(
                [Rota(1, 1_000, 1_100), Rota(2, 1_180, 1_200, explicado: kmExplicado)], [Carro()])).Explicacao);

        private readonly IRotaRepository _rotas = Substitute.For<IRotaRepository>();
        private readonly IVeiculoRepository _veiculos = Substitute.For<IVeiculoRepository>();
        private readonly IAbastecimentoRepository _abastecimentos = Substitute.For<IAbastecimentoRepository>();
        private readonly ICurrentUserService _usuario = Substitute.For<ICurrentUserService>();
        private readonly IAuditoriaService _auditoria = Substitute.For<IAuditoriaService>();

        private static readonly int[] OdometrosAbastecidos = [1_050, 1_080, 1_100, 1_101];

        public IntervalosSemRotaTests()
        {
            _usuario.EmpresaId.Returns(1);
            _veiculos.GetAllAsync(1).Returns([Carro()]);
            _veiculos.GetByIdAsync(1, 1).Returns(Carro());
        }

        private Task<bool> Explicar(int rotaId, string texto = "  Levado à oficina  ")
            => new ExplicarIntervaloHandler(_rotas, _veiculos, _usuario, _auditoria, NullLogger<ExplicarIntervaloHandler>.Instance)
                .HandleAsync(new ExplicarIntervaloCommand(rotaId, new ExplicarIntervaloRequest { Explicacao = texto }));

        [Fact]
        public async Task Listar_TrazRotasVizinhasEAbastecimentosDoIntervalo_MaisRecentePrimeiro()
        {
            _rotas.ListarPontosAsync(1).Returns([Rota(1, 1_000, 1_050), Rota(2, 1_100, 1_150)]);
            _rotas.ListarPorIdsAsync(1, Arg.Is<IReadOnlyCollection<int>>(ids => ids.Order().SequenceEqual(new List<int> { 1, 2 })))
                .Returns([new Rota { Id = 1 }, new Rota { Id = 2 }]);
            _abastecimentos.ListarPontosAsync(1, Arg.Any<IReadOnlyCollection<int>>()).Returns(
                [.. OdometrosAbastecidos.Select(km => new PontoDeAbastecimento(km, 1, Dia, km, 40, null, false))]);

            var lista = await new GetIntervalosSemRotaHandler(_rotas, _veiculos, _abastecimentos, _usuario).HandleAsync(new());

            Assert.Equal([(null, 50), (2, 50)], lista.Select(i => (i.Seguinte?.Id, i.Km)));
            Assert.Equal((1, "ABC1D23", "Strada"), (lista[1].Anterior!.Id, lista[1].VeiculoPlaca, lista[1].VeiculoNome));
            Assert.Equal([1_080, 1_100], lista[1].Abastecimentos.Select(a => a.Odometro));
        }

        [Fact]
        public async Task Listar_SemIntervalo_NaoConsultaODetalhe()
        {
            _rotas.ListarPontosAsync(1).Returns([Rota(1, 1_000, 1_200)]);

            Assert.Empty(await new GetIntervalosSemRotaHandler(_rotas, _veiculos, _abastecimentos, _usuario).HandleAsync(new()));
            await _rotas.DidNotReceive().ListarPorIdsAsync(Arg.Any<int>(), Arg.Any<IReadOnlyCollection<int>>());
        }

        [Fact]
        public async Task Explicar_GravaOKmDaContaEAudita()
        {
            var rota = new Rota { Id = 2, EmpresaId = 1, CodigoVeiculo = 1 };
            _rotas.GetByIdAsync(2, 1).Returns(rota);
            _rotas.ListarPontosAsync(1, 1).Returns([Rota(1, 1_000, 1_100), Rota(2, 1_180, 1_200)]);

            Assert.True(await Explicar(2));

            Assert.Equal((80, "Levado à oficina"), (rota.KmSemRotaExplicado, rota.ExplicacaoKmSemRota));
            await _rotas.Received(1).UpdateAsync(rota);
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Rota, AcoesAuditoria.Conferiu, 2,
                "Explicou 80 km sem rota do veículo ABC1D23, antes da rota #2: Levado à oficina");
        }

        [Fact]
        public async Task Explicar_RotaDeOutraEmpresa_NaoExiste_ESemIntervaloERecusado()
        {
            Assert.False(await Explicar(99));

            _rotas.GetByIdAsync(1, 1).Returns(new Rota { Id = 1, EmpresaId = 1, CodigoVeiculo = 1 });
            _rotas.ListarPontosAsync(1, 1).Returns([Rota(1, 1_000, 1_100)]);

            await Assert.ThrowsAsync<InvalidOperationException>(() => Explicar(1));
            await _rotas.DidNotReceive().UpdateAsync(Arg.Any<Rota>());
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(200, true)]
        [InlineData(201, false)]
        public void Validator_ExigeExplicacaoCurta(int tamanho, bool valida)
            => Assert.Equal(valida, new ExplicarIntervaloValidator()
                .Validate(new ExplicarIntervaloRequest { Explicacao = new string('x', tamanho) }).IsValid);
    }
}
