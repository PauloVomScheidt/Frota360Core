using Frota360.Application.DTOs.Indicador.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Indicadores;
using Frota360.Application.UseCases.Indicadores.Queries.GetCustoPorKm;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.ReadModels;
using NSubstitute;

namespace Frota360.Tests.UseCases.Indicadores
{
    /// <summary>RN37.</summary>
    public class CustoPorKmTests
    {
        private static readonly CategoriaVeiculo Van = new() { Id = 5, Nome = "Van" };

        private static Veiculo Carro(int id, int? categoria = 5, bool ativo = true)
            => new() { Id = id, Ativo = ativo, CategoriaVeiculoId = categoria, Categoria = categoria == 5 ? Van : null };
        private static TotalCustoPorVeiculo Custo(int id, decimal total, OrigemCusto origem = OrigemCusto.Abastecimento) => new(id, "V", "P", origem, total, 1);
        private static KmPorVeiculo Km(int id, int km) => new(id, "V", "P", km, 1);

        [Fact]
        public void ComparaComAMediaPonderadaDaCategoria()
        {
            var medidas = CustoPorKm.Medir([Carro(1), Carro(2)],
                [Custo(1, 500), Custo(1, 500, OrigemCusto.Manutencao), Custo(2, 1_000)], [Km(1, 500), Km(2, 1_500)]);

            Assert.All(medidas, m => Assert.Equal(1m, m.MediaDaCategoria));
            Assert.Equal([100m, -33.3m], medidas.Select(m => m.Diferenca));
            Assert.Equal((1, 0), (CustoPorKm.Acima(medidas, 20), CustoPorKm.Acima(medidas, 100)));
        }

        [Fact]
        public void UnicoDaCategoria_NaoTemComparacao()
        {
            var medidas = CustoPorKm.Medir([Carro(1), Carro(2, categoria: 6)], [Custo(1, 10), Custo(2, 10)], [Km(1, 10), Km(2, 10)]);

            Assert.All(medidas, m => Assert.Null(m.Diferenca));
            Assert.Null(CustoPorKm.Acima(medidas, 20));
        }

        [Fact]
        public void SemCategoria_Inativo_SemKm_OuSemCusto_FicamFora()
            => Assert.Empty(CustoPorKm.Medir([Carro(1, categoria: null), Carro(2, ativo: false), Carro(3), Carro(4)],
                [Custo(1, 10), Custo(2, 10), Custo(3, 10)], [Km(1, 10), Km(2, 10), Km(4, 10)]));

        [Fact]
        public async Task Consulta_OlhaTresMeses_EConfereSoOsComparados()
        {
            var (custos, veiculos, empresas, usuario) = (Substitute.For<ICustoRepository>(), Substitute.For<IVeiculoRepository>(), Substitute.For<IEmpresaRepository>(), Substitute.For<ICurrentUserService>());
            usuario.EmpresaId.Returns(7);
            empresas.GetByIdAsync(7).Returns(new Empresa());
            veiculos.GetAllAsync(7).Returns([Carro(1), Carro(2), Carro(3, categoria: null), Carro(4, categoria: null, ativo: false)]);
            var janela = new FiltroCusto(De: new DateTime(2025, 11, 1), Ate: new DateTime(2026, 1, 31));
            custos.SomarPorVeiculoAsync(7, janela).Returns([Custo(1, 100), Custo(2, 300)]);
            custos.SomarKmPorVeiculoAsync(7, janela).Returns([Km(1, 100), Km(2, 100)]);

            custos.ContarManutencoesSemCustoAsync(7, janela).Returns(new Dictionary<int, int> { [1] = 2, [3] = 5 });
            var (rotas, abastecimentos) = (Substitute.For<IRotaRepository>(), Substitute.For<IAbastecimentoRepository>());
            rotas.ListarPontosAsync(7).Returns([]);
            abastecimentos.ListarPontosAsync(7, Arg.Any<IReadOnlyCollection<int>>()).Returns([]);

            var resposta = await new GetCustoPorKmHandler(custos, veiculos, rotas, abastecimentos, empresas, usuario)
                .HandleAsync(new(new ConsultarIndicadorRequest { Ano = 2026, Mes = 1 }));

            Assert.Equal((20, 1, null, 2), (resposta.Meta, resposta.Acima, resposta.AcimaMesAnterior, resposta.Comparados));
            Assert.Equal([(2, 50m, true), (1, -50m, false)], resposta.Veiculos.Select(v => (v.VeiculoId, v.Diferenca!.Value, v.Acima)));
            Assert.Equal([("VeiculoSemCategoria", 1), ("ManutencaoSemCusto", 2)], resposta.PontosAConferir.Select(p => (p.Tipo, p.Quantidade)));
            Assert.Equal("Van", resposta.Veiculos[0].CategoriaNome);
        }
    }
}
