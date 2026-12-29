using Frota360.Application.DTOs.Indicador.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Indicadores;
using Frota360.Application.UseCases.Indicadores.Queries.GetUsoDaFrota;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Frota360.Tests.UseCases.Indicadores
{
    /// <summary>RN36. Novembro de 2026 começa num domingo e tem 21 dias de segunda a sexta.</summary>
    public class UsoDaFrotaTests
    {
        private static readonly MesDoIndicador Novembro = new(new DateTime(2026, 11, 1));
        private static readonly DateTime Dezembro = new(2026, 12, 15);

        private static PontoDeRota Rota(DateTime de, DateTime? ate) => new(1, 1, de, ate, 0, ate is null ? null : 10, null, null);
        private static Veiculo Carro(DateTime? desde = null, bool ativo = true) => new() { Id = 1, Ativo = ativo, DataInclusao = desde ?? new(2026, 1, 1) };
        private static UsoDoVeiculo? Medir(PontoDeRota[] rotas, Veiculo? veiculo = null, DateTime? hoje = null)
            => UsoDaFrota.Medir(rotas, [veiculo ?? Carro()], Novembro, hoje ?? Dezembro).SingleOrDefault();

        [Fact]
        public void ContaCadaDiaUmaVez_ESoDeSegundaASexta()
        {
            var uso = Medir([
                Rota(new(2026, 11, 3, 8, 0, 0), new(2026, 11, 3, 10, 0, 0)),
                Rota(new(2026, 11, 3, 14, 0, 0), new(2026, 11, 3, 18, 0, 0)),
                Rota(new(2026, 11, 6, 8, 0, 0), new(2026, 11, 9, 18, 0, 0)),
                Rota(new(2026, 11, 14), new(2026, 11, 15))]);

            Assert.Equal((3, 21), (uso!.DiasComRota, uso.DiasUteis));
            Assert.Equal(14.3m, uso.Percentual);
        }

        [Fact]
        public void RotaAberta_ContaSoODiaDaAbertura()
            => Assert.Equal(1, Medir([Rota(new(2026, 11, 3), null)])!.DiasComRota);

        [Fact]
        public void RotaQueAtravessaOMes_ContaSoOsDiasDele()
            => Assert.Equal(3, Medir([Rota(new(2026, 10, 29), new(2026, 11, 3)), Rota(new(2026, 11, 30, 23, 0, 0), new(2026, 12, 2))])!.DiasComRota);

        [Fact]
        public void MesCorrente_VaiAteOntem()
        {
            Assert.Equal(2, Medir([], hoje: new(2026, 11, 4))!.DiasUteis);
            Assert.Null(Medir([], hoje: new(2026, 11, 1)));
        }

        [Fact]
        public void VeiculoNovo_ContaDesdeOCadastro_OuDesdeAPrimeiraRota()
        {
            Assert.Equal(1, Medir([], Carro(new(2026, 11, 30)))!.DiasUteis);
            Assert.Equal(2, Medir([Rota(new(2026, 11, 27), new(2026, 11, 27))], Carro(new(2026, 11, 30)))!.DiasUteis);
            Assert.Null(Medir([], Carro(new(2026, 12, 1))));
        }

        [Fact]
        public void Inativo_FicaFora() => Assert.Null(Medir([], Carro(ativo: false)));

        [Fact]
        public async Task Consulta_OrdenaDoMenosUsado_ESomaAFrota()
        {
            var (rotas, veiculos, empresas, usuario) = (Substitute.For<IRotaRepository>(), Substitute.For<IVeiculoRepository>(), Substitute.For<IEmpresaRepository>(), Substitute.For<ICurrentUserService>());
            usuario.EmpresaId.Returns(7);
            empresas.GetByIdAsync(7).Returns(new Empresa());
            var parado = Carro();
            parado.Id = 2;
            veiculos.GetAllAsync(7).Returns([Carro(), parado]);
            rotas.ListarPontosAsync(7).Returns([Rota(new(2026, 11, 2), new(2026, 11, 30)), Rota(new(2026, 11, 30), null), Rota(new(2026, 12, 1), null)]);

            var resposta = await new GetUsoDaFrotaHandler(rotas, veiculos, empresas, usuario)
                .HandleAsync(new(new ConsultarIndicadorRequest { Ano = 2026, Mes = 11 }));

            Assert.Equal((70, 21, 42, 50m, 0m), (resposta.Meta, resposta.DiasComRota, resposta.DiasUteis, resposta.Percentual, resposta.PercentualMesAnterior));
            Assert.Equal(("RotaAberta", 1), Assert.Single(resposta.PontosAConferir.Select(p => (p.Tipo, p.Quantidade))));
            Assert.Equal([(2, 0m), (1, 100m)], resposta.Veiculos.Select(v => (v.VeiculoId, v.Percentual!.Value)));
        }
    }
}
