using System.Reflection;
using Frota360.Api.Controllers;
using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Exportacao;
using Frota360.Application.DTOs.Importacao.Request;
using Frota360.Application.DTOs.Importacao.Response;
using Frota360.Application.UseCases.Importacoes.Commands.ImportarPlanilha;
using Frota360.Application.UseCases.Importacoes.Queries.ConferirPlanilha;
using Frota360.Application.UseCases.Importacoes.Queries.GetModeloDeImportacao;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NSubstitute;

namespace Frota360.Api.Tests.Controllers
{
    public class ImportacaoControllerTests
    {
        private readonly IDispatcher _dispatcher = Substitute.For<IDispatcher>();
        private static readonly ImportarPlanilhaRequest Request = new() { Arquivo = [1] };

        private ImportacaoController Criar(bool valido = true) =>
            new(_dispatcher, valido ? Validacao.Aceita<ImportarPlanilhaRequest>() : Validacao.Recusa<ImportarPlanilhaRequest>());

        [Fact]
        public async Task Conferir_EImportar_DevemDevolverOResultado()
        {
            _dispatcher.SendAsync(Arg.Any<ConferirPlanilhaQuery>()).Returns(new ImportacaoConferidaResponse { PodeImportar = true });
            _dispatcher.SendAsync(Arg.Any<ImportarPlanilhaCommand>()).Returns(new ImportacaoConcluidaResponse { Veiculos = 2 });

            Assert.True(Resposta.Ok<ImportacaoConferidaResponse>(await Criar().Conferir(Request)).PodeImportar);
            Assert.Equal(2, Resposta.Ok<ImportacaoConcluidaResponse>(await Criar().Importar(Request), "Planilha importada com sucesso.").Veiculos);
        }

        [Fact]
        public async Task ArquivoRecusado_NaoDeveChegarAoHandler()
        {
            Resposta.Invalido(await Criar(valido: false).Conferir(Request));
            Resposta.Invalido(await Criar(valido: false).Importar(Request));
            Assert.Empty(_dispatcher.ReceivedCalls());
        }

        [Fact]
        public async Task Modelo_DeveBaixarOArquivo()
        {
            _dispatcher.SendAsync(Arg.Any<GetModeloDeImportacaoQuery>()).Returns(new ArquivoExportado("modelo.xlsx", [1]));
            Assert.Equal("modelo.xlsx", Assert.IsType<FileContentResult>(await Criar().Modelo()).FileDownloadName);
        }

        [Theory]
        [InlineData(nameof(ImportacaoController.Conferir))]
        [InlineData(nameof(ImportacaoController.Importar))]
        public void Envio_DeveTerLimiteDeTamanhoEDeFrequencia(string acao)
        {
            var metodo = typeof(ImportacaoController).GetMethod(acao)!;
            Assert.NotNull(metodo.GetCustomAttribute<RequestSizeLimitAttribute>());
            Assert.Equal(LimiteDeRequisicoes.Importacao, metodo.GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName);
        }

        [Fact]
        public void Importacao_DeveSerSoDeAdminESupervisor()
            => Assert.Equal("Admin,Supervisor", typeof(ImportacaoController).GetCustomAttribute<AuthorizeAttribute>()?.Roles);
    }
}
