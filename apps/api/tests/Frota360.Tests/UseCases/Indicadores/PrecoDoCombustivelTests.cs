using Frota360.Application.DTOs.Indicador.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Indicadores;
using Frota360.Application.UseCases.Indicadores.Queries.GetPrecoDoCombustivel;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.ReadModels;
using NSubstitute;

namespace Frota360.Tests.UseCases.Indicadores
{
    /// <summary>RN35.</summary>
    public class PrecoDoCombustivelTests
    {
        private static GastoPorPosto Gasto(int combustivel, int posto, decimal litros, decimal valor)
            => new(combustivel, $"Combustível {combustivel}", posto, $"Posto {posto}", litros, valor);

        [Fact]
        public void ComparaCadaCombustivelComOPostoMaisBaratoDele()
        {
            var postos = PrecoDoCombustivel.Medir([Gasto(1, 1, 100, 600), Gasto(1, 2, 100, 660), Gasto(2, 1, 50, 200), Gasto(2, 2, 50, 200)]);

            Assert.Equal([0m, 60m, 0m, 0m], postos.Select(p => p.ValorAMais));
            Assert.Equal(60m, PrecoDoCombustivel.ValorAMais(postos));
            Assert.Equal(3.8m, PrecoDoCombustivel.Percentual(postos));
        }

        [Fact]
        public void CompradoEmUmPostoSo_FicaForaDaConta()
        {
            var postos = PrecoDoCombustivel.Medir([Gasto(1, 1, 100, 600), Gasto(1, 2, 100, 660), Gasto(2, 1, 1_000, 9_000)]);

            Assert.Null(postos.Single(p => p.Gasto.TipoCombustivelId == 2).ValorAMais);
            Assert.Equal(5m, PrecoDoCombustivel.Percentual(postos));
            Assert.Null(PrecoDoCombustivel.Percentual(PrecoDoCombustivel.Medir([Gasto(2, 1, 10, 90)])));
            Assert.Null(PrecoDoCombustivel.Percentual([]));
        }

        [Fact]
        public async Task Consulta_BuscaOMesEOAnterior()
        {
            var (abastecimentos, empresas, usuario) = (Substitute.For<IAbastecimentoRepository>(), Substitute.For<IEmpresaRepository>(), Substitute.For<ICurrentUserService>());
            usuario.EmpresaId.Returns(7);
            empresas.GetByIdAsync(7).Returns(new Empresa());
            abastecimentos.SomarPorPostoAsync(7, new(2026, 1, 1), new(2026, 2, 1)).Returns([Gasto(1, 2, 3, 20), Gasto(1, 1, 3, 10)]);
            abastecimentos.SomarPorPostoAsync(7, new(2025, 12, 1), new(2026, 1, 1)).Returns([Gasto(1, 1, 1, 6), Gasto(1, 2, 1, 6)]);

            abastecimentos.ListarPontosAsync(7).Returns([]);

            var resposta = await new GetPrecoDoCombustivelHandler(abastecimentos, empresas, usuario)
                .HandleAsync(new(new ConsultarIndicadorRequest { Ano = 2026, Mes = 1 }));

            Assert.Equal((3, 10m, 50m, 0m), (resposta.Meta, resposta.ValorAMais, resposta.Percentual, resposta.PercentualMesAnterior));
            Assert.Equal([("Posto 1", 3.333m, 0m), ("Posto 2", 6.667m, 10m)], resposta.Postos.Select(p => (p.PostoNome, p.PrecoMedio, p.ValorAMais!.Value)));
        }
    }
}
