using Frota360.Api.Controllers;
using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.CategoriaVeiculo.Request;
using Frota360.Application.DTOs.CategoriaVeiculo.Response;
using Frota360.Application.UseCases.CategoriasVeiculo.Commands.CreateCategoriaVeiculo;
using Frota360.Application.UseCases.CategoriasVeiculo.Commands.DeleteCategoriaVeiculo;
using Frota360.Application.UseCases.CategoriasVeiculo.Commands.UpdateCategoriaVeiculo;
using Frota360.Application.UseCases.CategoriasVeiculo.Queries.GetAllCategoriasVeiculo;
using Frota360.Application.UseCases.CategoriasVeiculo.Queries.GetCategoriaVeiculoById;
using NSubstitute;

namespace Frota360.Api.Tests.Controllers
{
    public class CategoriaVeiculoControllerTests
    {
        private readonly IDispatcher _dispatcher = Substitute.For<IDispatcher>();

        private CategoriaVeiculoController Controller(bool valido = true) => valido
            ? new(_dispatcher, Validacao.Aceita<CreateCategoriaVeiculoRequest>(), Validacao.Aceita<UpdateCategoriaVeiculoRequest>())
            : new(_dispatcher, Validacao.Recusa<CreateCategoriaVeiculoRequest>(), Validacao.Recusa<UpdateCategoriaVeiculoRequest>());

        [Fact]
        public async Task GetAll_DeveRepassarOFiltroDeAtivos()
        {
            IEnumerable<CategoriaVeiculoResponse> categorias = [new() { Id = 1 }];
            _dispatcher.SendAsync(Arg.Is<GetAllCategoriasVeiculoQuery>(q => !q.ApenasAtivos)).Returns(categorias);

            Assert.Same(categorias, Resposta.Ok<IEnumerable<CategoriaVeiculoResponse>>(await Controller().GetAll()));
        }

        [Fact]
        public async Task GetById_DeveDevolverACategoriaOu404()
        {
            _dispatcher.SendAsync(Arg.Is<GetCategoriaVeiculoByIdQuery>(q => q.Id == 3)).Returns(new CategoriaVeiculoResponse { Id = 3 });

            Assert.Equal(3, Resposta.Ok<CategoriaVeiculoResponse>(await Controller().GetById(3)).Id);
            Resposta.NaoEncontrado(await Controller().GetById(4), "Categoria de veículo 4 não encontrada.");
        }

        [Fact]
        public async Task Create_DeveResponder201()
        {
            var request = new CreateCategoriaVeiculoRequest();
            _dispatcher.SendAsync(Arg.Is<CreateCategoriaVeiculoCommand>(c => c.Data == request)).Returns(new CategoriaVeiculoResponse { Id = 3 });

            Resposta.Criado<CategoriaVeiculoResponse>(await Controller().Create(request), 3, "Categoria de veículo cadastrada com sucesso.");
        }

        [Fact]
        public async Task Escrita_ComDadosInvalidos_DeveResponder400SemDespachar()
        {
            var controller = Controller(valido: false);

            Resposta.Invalido(await controller.Create(new CreateCategoriaVeiculoRequest()));
            Resposta.Invalido(await controller.Update(3, new UpdateCategoriaVeiculoRequest()));
            Assert.Empty(_dispatcher.ReceivedCalls());
        }

        [Fact]
        public async Task Update_DeveDevolverACategoriaOu404()
        {
            var request = new UpdateCategoriaVeiculoRequest();
            _dispatcher.SendAsync(Arg.Is<UpdateCategoriaVeiculoCommand>(c => c.Id == 3 && c.Data == request)).Returns(new CategoriaVeiculoResponse { Id = 3 });

            Resposta.Ok<CategoriaVeiculoResponse>(await Controller().Update(3, request), "Categoria de veículo atualizada com sucesso.");
            Resposta.NaoEncontrado(await Controller().Update(4, request), "Categoria de veículo 4 não encontrada.");
        }

        [Fact]
        public async Task Delete_DeveConfirmarOu404()
        {
            _dispatcher.SendAsync(Arg.Is<DeleteCategoriaVeiculoCommand>(c => c.Id == 3)).Returns(true);

            Resposta.OkSemDados(await Controller().Delete(3), "Categoria de veículo removida com sucesso.");
            Resposta.NaoEncontrado(await Controller().Delete(4), "Categoria de veículo 4 não encontrada.");
        }
    }
}
