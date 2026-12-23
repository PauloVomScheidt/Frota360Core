using System.Reflection;
using Frota360.Api.Controllers;
using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Documento.Request;
using Frota360.Application.DTOs.Documento.Response;
using Frota360.Application.UseCases.Documentos.Commands.CreateDocumento;
using Frota360.Application.UseCases.Documentos.Commands.DeleteDocumento;
using Frota360.Application.UseCases.Documentos.Commands.UpdateDocumento;
using Frota360.Application.UseCases.Documentos.Queries.GetAllDocumentos;
using Frota360.Application.UseCases.Documentos.Queries.GetDocumentoById;
using Frota360.Application.UseCases.Documentos.Queries.GetResumoDocumentos;
using Microsoft.AspNetCore.Authorization;
using NSubstitute;

namespace Frota360.Api.Tests.Controllers
{
    public class DocumentoControllerTests
    {
        private readonly IDispatcher _dispatcher = Substitute.For<IDispatcher>();

        private DocumentoController Controller(bool valido = true) => valido
            ? new(_dispatcher, Validacao.Aceita<CreateDocumentoRequest>(), Validacao.Aceita<UpdateDocumentoRequest>())
            : new(_dispatcher, Validacao.Recusa<CreateDocumentoRequest>(), Validacao.Recusa<UpdateDocumentoRequest>());

        [Fact]
        public async Task Consultas_DevemDevolverALista_OResumo_EODocumentoOu404()
        {
            var documento = new DocumentoResponse { Id = 7 };
            var resumo = new ResumoDocumentosResponse { Vencidos = 1 };
            _dispatcher.SendAsync(Arg.Any<GetAllDocumentosQuery>()).Returns([documento]);
            _dispatcher.SendAsync(Arg.Any<GetResumoDocumentosQuery>()).Returns(resumo);
            _dispatcher.SendAsync(Arg.Is<GetDocumentoByIdQuery>(q => q.Id == 7)).Returns(documento);

            Assert.Single(Resposta.Ok<IEnumerable<DocumentoResponse>>(await Controller().GetAll()));
            Assert.Same(resumo, Resposta.Ok<ResumoDocumentosResponse>(await Controller().GetResumo()));
            Assert.Same(documento, Resposta.Ok<DocumentoResponse>(await Controller().GetById(7)));
            Resposta.NaoEncontrado(await Controller().GetById(8), "Documento 8 não encontrado.");
        }

        [Fact]
        public async Task Create_DeveResponder201()
        {
            var request = new CreateDocumentoRequest();
            _dispatcher.SendAsync(Arg.Is<CreateDocumentoCommand>(c => c.Data == request)).Returns(new DocumentoResponse { Id = 7 });

            Resposta.Criado<DocumentoResponse>(await Controller().Create(request), 7, "Documento cadastrado com sucesso.");
        }

        [Fact]
        public async Task Escrita_ComDadosInvalidos_DeveResponder400SemDespachar()
        {
            Resposta.Invalido(await Controller(valido: false).Create(new CreateDocumentoRequest()));
            Resposta.Invalido(await Controller(valido: false).Update(7, new UpdateDocumentoRequest()));
            Assert.Empty(_dispatcher.ReceivedCalls());
        }

        [Fact]
        public async Task UpdateEDelete_DevemConfirmarOu404()
        {
            var request = new UpdateDocumentoRequest();
            _dispatcher.SendAsync(Arg.Is<UpdateDocumentoCommand>(c => c.Id == 7 && c.Data == request)).Returns(new DocumentoResponse { Id = 7 });
            _dispatcher.SendAsync(Arg.Is<DeleteDocumentoCommand>(c => c.Id == 7)).Returns(true);

            Resposta.Ok<DocumentoResponse>(await Controller().Update(7, request), "Documento atualizado com sucesso.");
            Resposta.NaoEncontrado(await Controller().Update(8, request), "Documento 8 não encontrado.");
            Resposta.OkSemDados(await Controller().Delete(7), "Documento removido com sucesso.");
            Resposta.NaoEncontrado(await Controller().Delete(8), "Documento 8 não encontrado.");
        }

        [Fact]
        public void Papeis_GestaoLe_ESoAdminESupervisorEscrevem()
        {
            Assert.Equal("Admin,Supervisor,Operador", typeof(DocumentoController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
            Assert.All(["Create", "Update", "Delete"], acao => Assert.Equal("Admin,Supervisor",
                typeof(DocumentoController).GetMethod(acao)!.GetCustomAttribute<AuthorizeAttribute>()!.Roles));
        }
    }
}
