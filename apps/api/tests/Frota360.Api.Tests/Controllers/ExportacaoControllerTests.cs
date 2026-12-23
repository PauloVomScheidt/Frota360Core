using System.Reflection;
using Frota360.Api.Controllers;
using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Abastecimento.Request;
using Frota360.Application.DTOs.Custo.Request;
using Frota360.Application.DTOs.Despesa.Request;
using Frota360.Application.DTOs.Exportacao;
using Frota360.Application.DTOs.Manutencao.Request;
using Frota360.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace Frota360.Api.Tests.Controllers
{
    /// <summary>O <c>GET /exportar</c> dos quatro recursos: o único endpoint que não responde no envelope.</summary>
    public class ExportacaoControllerTests
    {
        private readonly IDispatcher _dispatcher = Substitute.For<IDispatcher>();

        private Task<IActionResult> Exportar(string recurso, bool valido) => recurso switch
        {
            "custo" => new CustoController(_dispatcher, Validador<ConsultarCustosRequest>(valido), Validador<ResumoCustosRequest>(valido))
                .Exportar(new ConsultarCustosRequest()),
            "despesa" => new DespesaController(_dispatcher, Validador<CreateDespesaRequest>(valido),
                Validador<UpdateDespesaRequest>(valido), Validador<ConsultarDespesasRequest>(valido))
                .Exportar(new ConsultarDespesasRequest()),
            "abastecimento" => new AbastecimentoController(_dispatcher, Validador<CreateAbastecimentoRequest>(valido),
                Validador<UpdateAbastecimentoRequest>(valido), Validador<ConsultarAbastecimentosRequest>(valido))
                .Exportar(new ConsultarAbastecimentosRequest()),
            _ => new ManutencaoController(_dispatcher, Validador<CreateManutencaoRequest>(valido), Validador<UpdateManutencaoRequest>(valido),
                Validador<ConcluirManutencaoRequest>(valido), Validador<ConsultarManutencoesRequest>(valido),
                Validador<AgendarLoteRequest>(valido), Validador<RegistrarLoteRealizadoRequest>(valido))
                .Exportar(new ExportarManutencoesRequest())
        };

        private static FluentValidation.IValidator<T> Validador<T>(bool valido) => valido ? Validacao.Aceita<T>() : Validacao.Recusa<T>();

        [Theory]
        [InlineData("custo", "Filtro inválido.")]
        [InlineData("despesa", "Dados inválidos.")]
        [InlineData("abastecimento", "Dados inválidos.")]
        [InlineData("manutencao", "Dados inválidos.")]
        public async Task Exportar_DeveDevolverOArquivoOu400(string recurso, string mensagemDeErro)
        {
            Resposta.Invalido(await Exportar(recurso, valido: false), mensagemDeErro);
            Assert.Empty(_dispatcher.ReceivedCalls());

            _dispatcher.SendAsync(Arg.Any<IRequest<ArquivoExportado>>()).Returns(new ArquivoExportado("arquivo.xlsx", [1, 2]));

            var arquivo = Assert.IsType<FileContentResult>(await Exportar(recurso, valido: true));
            Assert.Equal("arquivo.xlsx", arquivo.FileDownloadName);
            Assert.Equal(ArquivoExportado.TipoDeConteudo, arquivo.ContentType);
            Assert.Equal([1, 2], arquivo.FileContents);
        }

        /// <summary>Abastecimento e manutenção são lidos pelo motorista; a planilha, que traz custo e a frota toda, não.</summary>
        [Theory]
        [InlineData(typeof(CustoController))]
        [InlineData(typeof(DespesaController))]
        [InlineData(typeof(AbastecimentoController))]
        [InlineData(typeof(ManutencaoController))]
        public void Exportar_DeveSerSoDaGestao(Type controller)
        {
            var papeis = controller.GetMethod("Exportar")!.GetCustomAttribute<AuthorizeAttribute>()?.Roles
                ?? controller.GetCustomAttribute<AuthorizeAttribute>()!.Roles;

            Assert.Equal(Roles.Gestao, papeis);
        }
    }
}
