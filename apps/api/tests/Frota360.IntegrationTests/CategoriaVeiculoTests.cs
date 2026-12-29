using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Frota360.IntegrationTests
{
    [Collection(BancoCollection.Nome)]
    public class CategoriaVeiculoTests(BancoFixture fixture)
    {
        [Fact]
        public async Task Catalogo_EFiltroDeCustos_DevemRespeitarACategoriaEAEmpresa()
        {
            await using var contexto = fixture.CriarContexto();
            var dia = new DateTime(2026, 11, 10);
            var (empresa, outra) = (new Empresa { Nome = Unicos.Texto("Empresa"), DataInclusao = dia }, new Empresa { Nome = Unicos.Texto("Outra"), DataInclusao = dia });
            contexto.AddRange(empresa, outra);
            await contexto.SaveChangesAsync();

            var categorias = new CategoriaVeiculoRepository(contexto);
            await categorias.AddRangeAsync([
                new CategoriaVeiculo { EmpresaId = empresa.Id, Nome = "Van", DataInclusao = dia },
                new CategoriaVeiculo { EmpresaId = empresa.Id, Nome = "Moto", Ativo = false, DataInclusao = dia },
                new CategoriaVeiculo { EmpresaId = outra.Id, Nome = "Van", DataInclusao = dia }]);
            var van = Assert.Single(await categorias.GetAllAsync(empresa.Id, apenasAtivos: true));
            Assert.Equal(["Moto", "Van"], (await categorias.GetAllAsync(empresa.Id)).Select(c => c.Nome));
            Assert.True(await categorias.ExisteNomeAsync(empresa.Id, "Van"));
            Assert.False(await categorias.ExisteNomeAsync(empresa.Id, "Van", van.Id));
            Assert.Null(await categorias.GetByIdAsync(van.Id, outra.Id));

            Veiculo Novo(int? categoriaId) => new()
            {
                EmpresaId = empresa.Id, NomeVeiculo = "V", MarcaVeiculo = "M", Placa = Unicos.Placa(), CategoriaVeiculoId = categoriaId, DataInclusao = dia
            };
            var (comVan, semCategoria) = (Novo(van.Id), Novo(null));
            var pessoa = new Usuario { EmpresaId = empresa.Id, Nome = "P", Email = Unicos.Email("cat"), SenhaHash = "x", Role = Roles.Motorista, DataInclusao = dia };
            var tipo = new TipoManutencao { EmpresaId = empresa.Id, Nome = "Óleo", DataInclusao = dia };
            var tipoDespesa = new TipoDespesa { EmpresaId = empresa.Id, Nome = "IPVA", DataInclusao = dia };
            var combustivel = new TipoCombustivel { EmpresaId = empresa.Id, Nome = "Etanol", DataInclusao = dia };
            var posto = new Posto { EmpresaId = empresa.Id, Nome = "Posto", DataInclusao = dia };
            contexto.AddRange(comVan, semCategoria, pessoa, tipo, tipoDespesa, combustivel, posto);
            await contexto.SaveChangesAsync();

            foreach (var (veiculo, valor) in new[] { (comVan, 100m), (semCategoria, 900m) })
                contexto.AddRange(
                    new Abastecimento
                    {
                        EmpresaId = empresa.Id, VeiculoId = veiculo.Id, MotoristaId = pessoa.Id, UsuarioId = pessoa.Id, TipoCombustivelId = combustivel.Id,
                        PostoId = posto.Id, Litros = 10, ValorLitro = valor / 10, Valor = valor, Odometro = 100, NotaFiscal = "1", DataAbastecimento = dia, DataInclusao = dia
                    },
                    new Manutencao
                    {
                        EmpresaId = empresa.Id, VeiculoId = veiculo.Id, TipoManutencaoId = tipo.Id, Status = StatusManutencao.Realizada,
                        DataRealizacao = dia, QuilometragemRealizada = 100, Custo = valor, DataInclusao = dia
                    },
                    new Manutencao
                    {
                        EmpresaId = empresa.Id, VeiculoId = veiculo.Id, TipoManutencaoId = tipo.Id, Status = StatusManutencao.Realizada,
                        DataRealizacao = dia, QuilometragemRealizada = 200, DataInclusao = dia
                    },
                    new Despesa { EmpresaId = empresa.Id, VeiculoId = veiculo.Id, TipoDespesaId = tipoDespesa.Id, Valor = valor, DataDespesa = dia, DataInclusao = dia },
                    new Rota
                    {
                        EmpresaId = empresa.Id, CodigoVeiculo = veiculo.Id, CodigoMotorista = pessoa.Id, EnderecoPartida = "A", EnderecoChegada = "B",
                        DataInicio = dia, DataFim = dia, KmInicial = 0, KmFinal = 100, KmPercorrido = 100, Ativo = false, DataInclusao = dia
                    });
            await contexto.SaveChangesAsync();
            contexto.ChangeTracker.Clear();

            var custos = new CustoRepository(contexto);
            var filtro = new FiltroCusto(CategoriaVeiculoId: van.Id);
            var (itens, total) = await custos.ConsultarAsync(empresa.Id, filtro, 1, 25);
            Assert.Equal((3, 300m), (total, itens.Sum(i => i.Valor)));
            Assert.Equal(300m, (await custos.SomarPorVeiculoAsync(empresa.Id, filtro)).Sum(v => v.Total));
            Assert.Equal(300m, (await custos.SomarPorMesAsync(empresa.Id, filtro)).Sum(m => m.Total));
            Assert.Equal((comVan.Id, 1), Assert.Single((await custos.ContarManutencoesSemCustoAsync(empresa.Id, filtro)).Select(s => (s.Key, s.Value))));
            Assert.Equal(comVan.Id, Assert.Single(await custos.SomarKmPorVeiculoAsync(empresa.Id, filtro)).VeiculoId);
            Assert.Equal(comVan.Id, Assert.Single(await custos.SomarConsumoPorVeiculoAsync(empresa.Id, filtro)).VeiculoId);

            var veiculos = new VeiculoRepository(contexto);
            Assert.Equal("Van", (await veiculos.GetAllAsync(empresa.Id)).Single(v => v.Id == comVan.Id).Categoria!.Nome);
            Assert.True(await veiculos.ExisteComCategoriaAsync(empresa.Id, van.Id));
            Assert.False(await veiculos.ExisteComCategoriaAsync(outra.Id, van.Id));
            await Assert.ThrowsAsync<DbUpdateException>(async () =>
                await categorias.DeleteAsync((await categorias.GetByIdAsync(van.Id, empresa.Id))!));
        }
    }
}
