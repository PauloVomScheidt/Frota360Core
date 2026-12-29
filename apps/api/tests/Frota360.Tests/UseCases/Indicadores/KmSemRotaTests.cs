using Frota360.Application.DTOs.Indicador.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Indicadores;
using Frota360.Application.UseCases.Indicadores.Queries.GetKmSemRota;
using Frota360.Application.UseCases.Rotas;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Frota360.Tests.UseCases.Indicadores
{
    /// <summary>RN34.</summary>
    public class KmSemRotaTests
    {
        private static readonly MesDoIndicador Novembro = new(new DateTime(2026, 11, 1));
        private static readonly DateTime Hoje = new(2026, 11, 20);

        private static PontoDeRota Rota(int id, DateTime em, int de, int? ate, int? explicado = null)
            => new(id, 1, em, ate is null ? null : em.AddHours(2), de, ate, explicado, explicado is null ? null : "Lavagem");

        private static KmSemRota Medir(PontoDeRota[] rotas, int odometro, MesDoIndicador? mes = null)
        {
            var veiculos = new[] { new Veiculo { Id = 1, Quilometragem = odometro } };
            return KmSemRota.Medir(rotas, IntervalosSemRota.Calcular(rotas, veiculos), mes ?? Novembro, Hoje);
        }

        [Fact]
        public void Explicado_SaiDoNumerador_MasFicaNoTotal()
        {
            var medida = Medir([
                Rota(1, new(2026, 11, 2), 0, 100),
                Rota(2, new(2026, 11, 3), 150, 250),
                Rota(3, new(2026, 11, 4), 300, 400, explicado: 50)], 400);

            Assert.Equal(new KmSemRota(1, 50, 400), medida);
            Assert.Equal(12.5m, medida.Percentual);
        }

        [Fact]
        public void Intervalo_EntraNoMesDaRotaSeguinte_EOUltimoTrechoNoCorrente()
        {
            PontoDeRota[] rotas = [Rota(1, new(2026, 10, 30), 0, 100), Rota(2, new(2026, 11, 3), 150, 250)];

            Assert.Equal(new KmSemRota(2, 100, 200), Medir(rotas, 300));
            Assert.Equal(new KmSemRota(0, 0, 100), Medir(rotas, 300, Novembro.Anterior));
        }

        [Fact]
        public void SemRotaNoMes_NaoHaPercentual() => Assert.Null(Medir([], 500).Percentual);

        [Fact]
        public async Task Consulta_UsaAMetaDaEmpresa()
        {
            var (rotas, veiculos, empresas, usuario) = (Substitute.For<IRotaRepository>(), Substitute.For<IVeiculoRepository>(), Substitute.For<IEmpresaRepository>(), Substitute.For<ICurrentUserService>());
            usuario.EmpresaId.Returns(7);
            empresas.GetByIdAsync(7).Returns(new Empresa { Metas = new() { KmSemRota = 8 } });
            veiculos.GetAllAsync(7).Returns([new Veiculo { Id = 1, Quilometragem = 250 }]);
            rotas.ListarPontosAsync(7).Returns([Rota(1, new(2026, 10, 30), 0, 100), Rota(2, new(2026, 11, 3), 150, 250)]);

            var resposta = await new GetKmSemRotaHandler(rotas, veiculos, empresas, usuario)
                .HandleAsync(new(new ConsultarIndicadorRequest { Ano = 2026, Mes = 11 }));

            Assert.Equal((2026, 11, 8, 1, 50, 150), (resposta.Ano, resposta.Mes, resposta.Meta, resposta.Intervalos, resposta.KmSemExplicacao, resposta.KmTotal));
            Assert.Empty(resposta.PontosAConferir);
            Assert.Equal((33.3m, 0m), (resposta.Percentual, resposta.PercentualMesAnterior));
        }
    }
}
