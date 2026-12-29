using Frota360.Application.DTOs.Backoffice.Request;
using Frota360.Application.DTOs.Convite.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.Services;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Frota360.Tests.Services
{
    public class BackofficeServiceTests
    {
        private readonly IEmpresaRepository _empresas = Substitute.For<IEmpresaRepository>();
        private readonly IConviteService _convites = Substitute.For<IConviteService>();
        private readonly ITipoManutencaoRepository _tiposManutencao = Substitute.For<ITipoManutencaoRepository>();
        private readonly ITipoDespesaRepository _tiposDespesa = Substitute.For<ITipoDespesaRepository>();
        private readonly ITipoCombustivelRepository _tiposCombustivel = Substitute.For<ITipoCombustivelRepository>();
        private readonly ICategoriaVeiculoRepository _categorias = Substitute.For<ICategoriaVeiculoRepository>();

        public BackofficeServiceTests()
        {
            _empresas.AddAsync(Arg.Any<Empresa>()).Returns(c =>
            {
                var empresa = c.Arg<Empresa>();
                empresa.Id = 9;
                return empresa;
            });
            _convites.CriarParaEmpresaAsync(9, null, "admin@empresa.com", Roles.Admin)
                .Returns(new ConviteCriadoResponse { LinkConvite = "https://app/convite?token=x" });
        }

        private BackofficeService Servico() =>
            new(_empresas, _convites, _tiposManutencao, _tiposDespesa, _tiposCombustivel, _categorias,
                NullLogger<BackofficeService>.Instance);

        private static ProvisionarEmpresaRequest Pedido(string? cnpj = "12.345.678/0001-90") => new()
        {
            NomeEmpresa = "Transportes Exemplo",
            CNPJ = cnpj,
            EmailAdmin = "admin@empresa.com"
        };

        [Fact]
        public async Task Provisionar_DeveCriarEmpresaSemearOsQuatroCatalogosEConvidarOAdmin()
        {
            var resposta = await Servico().ProvisionarEmpresaAsync(Pedido());

            Assert.Equal(9, resposta.EmpresaId);
            Assert.Equal("Transportes Exemplo", resposta.NomeEmpresa);
            Assert.Equal("https://app/convite?token=x", resposta.LinkConvite);
            await _tiposManutencao.Received(1).AddRangeAsync(Arg.Is<IEnumerable<TipoManutencao>>(t =>
                t.Count() == TiposManutencaoPadrao.Itens.Count && t.All(i => i.EmpresaId == 9 && i.Ativo)));
            await _tiposDespesa.Received(1).AddRangeAsync(Arg.Is<IEnumerable<TipoDespesa>>(t =>
                t.Count() == TiposDespesaPadrao.Itens.Count && t.All(i => i.EmpresaId == 9)
                && t.Single(i => i.ExigeMotorista).Nome == "Multa de trânsito"));
            await _tiposCombustivel.Received(1).AddRangeAsync(Arg.Is<IEnumerable<TipoCombustivel>>(t =>
                t.Count() == TiposCombustivelPadrao.Itens.Count && t.All(i => i.EmpresaId == 9)));
            await _categorias.Received(1).AddRangeAsync(Arg.Is<IEnumerable<CategoriaVeiculo>>(t =>
                t.Count() == 6 && t.All(i => i.EmpresaId == 9 && i.Ativo)));
        }

        [Fact]
        public async Task Provisionar_ComCnpjJaCadastrado_DeveRecusarSemCriarNada()
        {
            _empresas.ExisteCnpjAsync("12.345.678/0001-90").Returns(true);

            await Assert.ThrowsAsync<InvalidOperationException>(() => Servico().ProvisionarEmpresaAsync(Pedido()));

            await _empresas.DidNotReceive().AddAsync(Arg.Any<Empresa>());
        }

        [Fact]
        public async Task Provisionar_CnpjEmBranco_DeveGravarNuloSemConsultarDuplicidade()
        {
            await Servico().ProvisionarEmpresaAsync(Pedido(cnpj: "  "));

            await _empresas.DidNotReceive().ExisteCnpjAsync(Arg.Any<string>());
            await _empresas.Received(1).AddAsync(Arg.Is<Empresa>(e => e.CNPJ == null && e.Ativo));
        }
    }
}
