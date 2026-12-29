using System.Reflection;
using Frota360.Api.Controllers;
using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Indicador.Request;
using Frota360.Application.DTOs.Indicador.Response;
using Frota360.Application.UseCases.Indicadores.Commands.AlterarMetas;
using Frota360.Application.UseCases.Indicadores.Queries.GetCustoPorKm;
using Frota360.Application.UseCases.Indicadores.Queries.GetKmSemRota;
using Frota360.Application.UseCases.Indicadores.Queries.GetManutencaoNoPrazo;
using Frota360.Application.UseCases.Indicadores.Queries.GetPrecoDoCombustivel;
using Frota360.Application.UseCases.Indicadores.Queries.GetUsoDaFrota;
using Frota360.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using NSubstitute;

namespace Frota360.Api.Tests.Controllers
{
    public class IndicadorControllerTests
    {
        private readonly IDispatcher _dispatcher = Substitute.For<IDispatcher>();

        private IndicadorController Controller(bool valido = true) => valido
            ? new(_dispatcher, Validacao.Aceita<ConsultarIndicadorRequest>(), Validacao.Aceita<AlterarMetasRequest>())
            : new(_dispatcher, Validacao.Recusa<ConsultarIndicadorRequest>(), Validacao.Recusa<AlterarMetasRequest>());

        [Fact]
        public async Task ManutencaoNoPrazo_DeveDevolverOIndicador()
        {
            var filtro = new ConsultarIndicadorRequest { Ano = 2026, Mes = 11 };
            var indicador = new ManutencaoNoPrazoResponse { Total = 21 };
            _dispatcher.SendAsync(Arg.Is<GetManutencaoNoPrazoQuery>(q => q.Filtro == filtro)).Returns(indicador);

            Assert.Same(indicador, Resposta.Ok<ManutencaoNoPrazoResponse>(await Controller().ManutencaoNoPrazo(filtro)));
        }

        [Fact]
        public async Task Demais_DevemDespacharAPropriaConsulta()
        {
            var filtro = new ConsultarIndicadorRequest();
            var (km, preco, uso, custo) = (new KmSemRotaResponse(), new PrecoDoCombustivelResponse(), new UsoDaFrotaResponse(), new CustoPorKmResponse());
            _dispatcher.SendAsync(Arg.Is<GetKmSemRotaQuery>(q => q.Filtro == filtro)).Returns(km);
            _dispatcher.SendAsync(Arg.Is<GetPrecoDoCombustivelQuery>(q => q.Filtro == filtro)).Returns(preco);
            _dispatcher.SendAsync(Arg.Is<GetUsoDaFrotaQuery>(q => q.Filtro == filtro)).Returns(uso);
            _dispatcher.SendAsync(Arg.Is<GetCustoPorKmQuery>(q => q.Filtro == filtro)).Returns(custo);

            Assert.Same(km, Resposta.Ok<KmSemRotaResponse>(await Controller().KmSemRota(filtro)));
            Assert.Same(preco, Resposta.Ok<PrecoDoCombustivelResponse>(await Controller().PrecoDoCombustivel(filtro)));
            Assert.Same(uso, Resposta.Ok<UsoDaFrotaResponse>(await Controller().UsoDaFrota(filtro)));
            Assert.Same(custo, Resposta.Ok<CustoPorKmResponse>(await Controller().CustoPorKm(filtro)));
        }

        [Fact]
        public async Task AlterarMetas_DeveConfirmar()
        {
            var request = new AlterarMetasRequest { ManutencaoNoPrazo = 95 };

            Resposta.OkSemDados(await Controller().AlterarMetas(request), "Metas alteradas com sucesso.");
            await _dispatcher.Received(1).SendAsync(Arg.Is<AlterarMetasCommand>(c => c.Data == request));
        }

        [Fact]
        public async Task Invalidos_DevemResponder400SemDespachar()
        {
            Resposta.Invalido(await Controller(false).ManutencaoNoPrazo(new()), "Filtro inválido.");
            Resposta.Invalido(await Controller(false).AlterarMetas(new()));
            Assert.Empty(_dispatcher.ReceivedCalls());
        }

        [Fact]
        public void Leitura_EDaGestao_EAMetaSoDoAdmin()
        {
            Assert.Equal(Roles.Gestao, typeof(IndicadorController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
            Assert.Equal(Roles.Admin, typeof(IndicadorController).GetMethod(nameof(IndicadorController.AlterarMetas))!
                .GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        }
    }
}
