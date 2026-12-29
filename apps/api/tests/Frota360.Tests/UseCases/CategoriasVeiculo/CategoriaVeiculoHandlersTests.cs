using Frota360.Application.Common;
using Frota360.Application.DTOs.CategoriaVeiculo.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.CategoriasVeiculo.Commands.CreateCategoriaVeiculo;
using Frota360.Application.UseCases.CategoriasVeiculo.Commands.DeleteCategoriaVeiculo;
using Frota360.Application.UseCases.CategoriasVeiculo.Commands.UpdateCategoriaVeiculo;
using Frota360.Application.UseCases.CategoriasVeiculo.Queries.GetAllCategoriasVeiculo;
using Frota360.Application.UseCases.CategoriasVeiculo.Queries.GetCategoriaVeiculoById;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Frota360.Tests.UseCases.CategoriasVeiculo
{
    public class CategoriaVeiculoHandlersTests
    {
        private readonly ICategoriaVeiculoRepository _repository = Substitute.For<ICategoriaVeiculoRepository>();
        private readonly IVeiculoRepository _veiculoRepository = Substitute.For<IVeiculoRepository>();
        private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
        private readonly IAuditoriaService _auditoria = Substitute.For<IAuditoriaService>();

        public CategoriaVeiculoHandlersTests() => _currentUser.EmpresaId.Returns(1);

        private CreateCategoriaVeiculoHandler CriarCreateHandler() =>
            new(_repository, _currentUser, _auditoria, NullLogger<CreateCategoriaVeiculoHandler>.Instance);

        private UpdateCategoriaVeiculoHandler CriarUpdateHandler() =>
            new(_repository, _currentUser, _auditoria, NullLogger<UpdateCategoriaVeiculoHandler>.Instance);

        private DeleteCategoriaVeiculoHandler CriarDeleteHandler() =>
            new(_repository, _veiculoRepository, _currentUser, _auditoria,
                NullLogger<DeleteCategoriaVeiculoHandler>.Instance);

        private GetAllCategoriasVeiculoHandler CriarGetAllHandler() =>
            new(_repository, _currentUser, NullLogger<GetAllCategoriasVeiculoHandler>.Instance);

        private static CategoriaVeiculo NovaCategoria(int id = 1, string nome = "Van e furgão", bool ativo = true) =>
            new() { Id = id, EmpresaId = 1, Nome = nome, Ativo = ativo };

        [Fact]
        public async Task Create_DevePersistirEscopadoNaEmpresaEMapearResposta()
        {
            _repository.AddAsync(Arg.Any<CategoriaVeiculo>()).Returns(c => c.Arg<CategoriaVeiculo>());

            var handler = CriarCreateHandler();
            var resposta = await handler.HandleAsync(
                new CreateCategoriaVeiculoCommand(new CreateCategoriaVeiculoRequest { Nome = "  Van e furgão  " }));

            await _repository.Received(1).AddAsync(Arg.Is<CategoriaVeiculo>(c => c.EmpresaId == 1));
            Assert.Equal("Van e furgão", resposta.Nome);
            Assert.True(resposta.Ativo);
        }

        [Fact]
        public async Task Create_ComNomeJaUsadoNaEmpresa_DeveRecusar()
        {
            _repository.ExisteNomeAsync(1, "Van e furgão", null).Returns(true);

            var handler = CriarCreateHandler();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => handler.HandleAsync(new CreateCategoriaVeiculoCommand(
                    new CreateCategoriaVeiculoRequest { Nome = "Van e furgão" })));
        }

        [Fact]
        public async Task Create_DeveRegistrarAuditoria()
        {
            _repository.AddAsync(Arg.Any<CategoriaVeiculo>()).Returns(c => c.Arg<CategoriaVeiculo>());

            var handler = CriarCreateHandler();
            await handler.HandleAsync(new CreateCategoriaVeiculoCommand(
                new CreateCategoriaVeiculoRequest { Nome = "Van e furgão" }));

            await _auditoria.Received(1).RegistrarAsync(
                EntidadesAuditadas.CategoriaVeiculo, AcoesAuditoria.Criou,
                Arg.Any<int?>(), Arg.Any<string>(), Arg.Any<IEnumerable<AlteracaoCampo>?>());
        }

        [Fact]
        public async Task Update_DeveEscoparNaEmpresaERegistrarODiff()
        {
            _repository.GetByIdAsync(1, 1).Returns(NovaCategoria());
            _repository.UpdateAsync(Arg.Any<CategoriaVeiculo>()).Returns(c => c.Arg<CategoriaVeiculo>());

            var handler = CriarUpdateHandler();
            var resposta = await handler.HandleAsync(new UpdateCategoriaVeiculoCommand(1,
                new UpdateCategoriaVeiculoRequest { Nome = "Van grande", Ativo = false }));

            await _repository.Received(1).GetByIdAsync(1, 1);
            Assert.NotNull(resposta);
            Assert.False(resposta.Ativo);

            await _auditoria.Received(1).RegistrarAsync(
                EntidadesAuditadas.CategoriaVeiculo, AcoesAuditoria.Atualizou, 1, Arg.Any<string>(),
                Arg.Is<IEnumerable<AlteracaoCampo>?>(a => a != null && a.Any(c => c.Campo == "Nome")));
        }

        [Fact]
        public async Task Update_Inexistente_DeveDevolverNulo()
        {
            _repository.GetByIdAsync(1, 1).Returns((CategoriaVeiculo?)null);

            var handler = CriarUpdateHandler();
            var resposta = await handler.HandleAsync(new UpdateCategoriaVeiculoCommand(1,
                new UpdateCategoriaVeiculoRequest { Nome = "Van e furgão" }));

            Assert.Null(resposta);
        }

        [Fact]
        public async Task Delete_EmUso_DeveRecusarPedindoParaInativar()
        {
            _repository.GetByIdAsync(1, 1).Returns(NovaCategoria());
            _veiculoRepository.ExisteComCategoriaAsync(1, 1).Returns(true);

            var handler = CriarDeleteHandler();

            var erro = await Assert.ThrowsAsync<InvalidOperationException>(
                () => handler.HandleAsync(new DeleteCategoriaVeiculoCommand(1)));

            Assert.Contains("Inative-a", erro.Message);
            await _repository.DidNotReceive().DeleteAsync(Arg.Any<CategoriaVeiculo>());
        }

        [Fact]
        public async Task Delete_SemUso_DeveRemoverERegistrarAuditoria()
        {
            _repository.GetByIdAsync(1, 1).Returns(NovaCategoria());
            _veiculoRepository.ExisteComCategoriaAsync(1, 1).Returns(false);

            var handler = CriarDeleteHandler();
            var removido = await handler.HandleAsync(new DeleteCategoriaVeiculoCommand(1));

            Assert.True(removido);
            await _auditoria.Received(1).RegistrarAsync(
                EntidadesAuditadas.CategoriaVeiculo, AcoesAuditoria.Excluiu, 1, Arg.Any<string>(),
                Arg.Any<IEnumerable<AlteracaoCampo>?>());
        }

        [Fact]
        public async Task GetAll_DeveEscoparNaEmpresaERepassarApenasAtivos()
        {
            _repository.GetAllAsync(Arg.Any<int>(), Arg.Any<bool>()).Returns([NovaCategoria()]);

            var handler = CriarGetAllHandler();
            await handler.HandleAsync(new GetAllCategoriasVeiculoQuery(ApenasAtivos: true));

            await _repository.Received(1).GetAllAsync(1, true);
        }

        [Fact]
        public async Task GetCategoriaVeiculoById_QuandoExiste_DeveDevolverOMapeamento()
        {
            _repository.GetByIdAsync(7, 1).Returns(NovaCategoria(7));

            var resultado = await new GetCategoriaVeiculoByIdHandler(_repository, _currentUser, NullLogger<GetCategoriaVeiculoByIdHandler>.Instance).HandleAsync(new GetCategoriaVeiculoByIdQuery(7));

            Assert.NotNull(resultado);
            Assert.Equal(7, resultado.Id);
        }

        [Fact]
        public async Task GetCategoriaVeiculoById_QuandoNaoExisteNaEmpresa_DeveDevolverNull()
        {
            _repository.GetByIdAsync(7, 1).Returns((CategoriaVeiculo?)null);

            var resultado = await new GetCategoriaVeiculoByIdHandler(_repository, _currentUser, NullLogger<GetCategoriaVeiculoByIdHandler>.Instance).HandleAsync(new GetCategoriaVeiculoByIdQuery(7));

            Assert.Null(resultado);
        }
    }
}
