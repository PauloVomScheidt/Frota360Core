using Frota360.Application.Common;
using Frota360.Application.DTOs.TipoManutencao.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.TiposManutencao.Commands.CreateTipoManutencao;
using Frota360.Application.UseCases.TiposManutencao.Commands.DeleteTipoManutencao;
using Frota360.Application.UseCases.TiposManutencao.Commands.UpdateTipoManutencao;
using Frota360.Application.UseCases.TiposManutencao.Queries.GetAllTiposManutencao;
using Frota360.Application.UseCases.TiposManutencao.Queries.GetTipoManutencaoById;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Frota360.Tests.UseCases.TiposManutencao
{
    public class TipoManutencaoHandlersTests
    {
        private readonly ITipoManutencaoRepository _repository = Substitute.For<ITipoManutencaoRepository>();
        private readonly IManutencaoRepository _manutencaoRepository = Substitute.For<IManutencaoRepository>();
        private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
        private readonly IAuditoriaService _auditoria = Substitute.For<IAuditoriaService>();

        public TipoManutencaoHandlersTests() => _currentUser.EmpresaId.Returns(1);

        private CreateTipoManutencaoHandler CriarCreateHandler() =>
            new(_repository, _currentUser, _auditoria, NullLogger<CreateTipoManutencaoHandler>.Instance);

        private UpdateTipoManutencaoHandler CriarUpdateHandler() =>
            new(_repository, _currentUser, _auditoria, NullLogger<UpdateTipoManutencaoHandler>.Instance);

        private DeleteTipoManutencaoHandler CriarDeleteHandler() =>
            new(_repository, _manutencaoRepository, _currentUser, _auditoria,
                NullLogger<DeleteTipoManutencaoHandler>.Instance);

        private static TipoManutencao NovoTipo(int id = 1, string nome = "Troca de óleo", int? intervaloKm = 10_000, bool ativo = true) =>
            new() { Id = id, EmpresaId = 1, Nome = nome, IntervaloKm = intervaloKm, Ativo = ativo };

        [Theory]
        [InlineData(10_000, null, "a cada 10000 km")]
        [InlineData(null, 1, "a cada 1 mês")]
        [InlineData(10_000, 6, "a cada 10000 km ou 6 meses")]
        [InlineData(null, null, "sem intervalo definido")]
        public async Task Create_DevePersistirSemEspacosEDescreverOIntervaloNaAuditoria(int? intervaloKm, int? intervaloMeses, string trecho)
        {
            _repository.AddAsync(Arg.Any<TipoManutencao>()).Returns(c => c.Arg<TipoManutencao>());

            var resposta = await CriarCreateHandler().HandleAsync(new CreateTipoManutencaoCommand(
                new CreateTipoManutencaoRequest { Nome = "  Troca de óleo  ", IntervaloKm = intervaloKm, IntervaloMeses = intervaloMeses }));

            await _repository.Received(1).AddAsync(Arg.Is<TipoManutencao>(t => t.EmpresaId == 1 && t.Ativo));
            Assert.Equal("Troca de óleo", resposta.Nome);
            Assert.Equal(intervaloMeses, resposta.IntervaloMeses);
            await _auditoria.Received(1).RegistrarAsync(
                EntidadesAuditadas.TipoManutencao, AcoesAuditoria.Criou, Arg.Any<int?>(),
                Arg.Is<string>(d => d.Contains(trecho)), Arg.Any<IEnumerable<AlteracaoCampo>?>());
        }

        [Fact]
        public async Task Create_ComNomeJaUsadoNaEmpresa_DeveRecusar()
        {
            _repository.ExisteNomeAsync(1, "Troca de óleo", null).Returns(true);

            await Assert.ThrowsAsync<InvalidOperationException>(() => CriarCreateHandler().HandleAsync(
                new CreateTipoManutencaoCommand(new CreateTipoManutencaoRequest { Nome = "Troca de óleo" })));

            await _repository.DidNotReceive().AddAsync(Arg.Any<TipoManutencao>());
        }

        [Fact]
        public async Task Create_FalhaDeInfraestrutura_DevePropagar()
        {
            _repository.AddAsync(Arg.Any<TipoManutencao>()).ThrowsAsync(new TimeoutException());

            await Assert.ThrowsAsync<TimeoutException>(() => CriarCreateHandler().HandleAsync(
                new CreateTipoManutencaoCommand(new CreateTipoManutencaoRequest { Nome = "Alinhamento" })));
        }

        [Fact]
        public async Task Update_DeveEscoparNaEmpresaERegistrarODiff()
        {
            _repository.GetByIdAsync(1, 1).Returns(NovoTipo());
            _repository.UpdateAsync(Arg.Any<TipoManutencao>()).Returns(c => c.Arg<TipoManutencao>());

            var resposta = await CriarUpdateHandler().HandleAsync(new UpdateTipoManutencaoCommand(1,
                new UpdateTipoManutencaoRequest { Nome = "Troca de óleo e filtro", IntervaloKm = 15_000, Ativo = false }));

            Assert.NotNull(resposta);
            Assert.False(resposta.Ativo);
            await _auditoria.Received(1).RegistrarAsync(
                EntidadesAuditadas.TipoManutencao, AcoesAuditoria.Atualizou, 1, Arg.Any<string>(),
                Arg.Is<IEnumerable<AlteracaoCampo>?>(a => a != null
                    && a.Any(c => c.Campo == "Nome") && a.Any(c => c.Campo == "Intervalo (km)")));
        }

        [Fact]
        public async Task Update_ComNomeDeOutroTipo_DeveRecusar()
        {
            _repository.GetByIdAsync(1, 1).Returns(NovoTipo());
            _repository.ExisteNomeAsync(1, "Alinhamento", 1).Returns(true);

            await Assert.ThrowsAsync<InvalidOperationException>(() => CriarUpdateHandler().HandleAsync(
                new UpdateTipoManutencaoCommand(1, new UpdateTipoManutencaoRequest { Nome = "Alinhamento" })));

            await _repository.DidNotReceive().UpdateAsync(Arg.Any<TipoManutencao>());
        }

        [Fact]
        public async Task Update_TipoInexistente_DeveDevolverNulo()
        {
            _repository.GetByIdAsync(1, 1).Returns((TipoManutencao?)null);

            var resposta = await CriarUpdateHandler().HandleAsync(new UpdateTipoManutencaoCommand(1,
                new UpdateTipoManutencaoRequest { Nome = "Troca de óleo" }));

            Assert.Null(resposta);
        }

        [Fact]
        public async Task Update_FalhaDeInfraestrutura_DevePropagar()
        {
            _repository.GetByIdAsync(1, 1).ThrowsAsync(new TimeoutException());

            await Assert.ThrowsAsync<TimeoutException>(() => CriarUpdateHandler().HandleAsync(
                new UpdateTipoManutencaoCommand(1, new UpdateTipoManutencaoRequest { Nome = "Troca de óleo" })));
        }

        [Fact]
        public async Task Delete_ComTipoEmUso_DeveRecusarPedindoParaInativar()
        {
            _repository.GetByIdAsync(1, 1).Returns(NovoTipo());
            _manutencaoRepository.ExisteComTipoAsync(1, 1).Returns(true);

            var erro = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CriarDeleteHandler().HandleAsync(new DeleteTipoManutencaoCommand(1)));

            Assert.Contains("Inative-o", erro.Message);
            await _repository.DidNotReceive().DeleteAsync(Arg.Any<TipoManutencao>());
        }

        [Fact]
        public async Task Delete_ComTipoSemUso_DeveRemoverERegistrarAuditoria()
        {
            _repository.GetByIdAsync(1, 1).Returns(NovoTipo());

            var removido = await CriarDeleteHandler().HandleAsync(new DeleteTipoManutencaoCommand(1));

            Assert.True(removido);
            await _auditoria.Received(1).RegistrarAsync(
                EntidadesAuditadas.TipoManutencao, AcoesAuditoria.Excluiu, 1, Arg.Any<string>(),
                Arg.Any<IEnumerable<AlteracaoCampo>?>());
        }

        [Fact]
        public async Task Delete_TipoInexistente_DeveDevolverFalse()
        {
            _repository.GetByIdAsync(1, 1).Returns((TipoManutencao?)null);

            Assert.False(await CriarDeleteHandler().HandleAsync(new DeleteTipoManutencaoCommand(1)));
        }

        [Fact]
        public async Task Delete_FalhaDeInfraestrutura_DevePropagar()
        {
            _repository.GetByIdAsync(1, 1).ThrowsAsync(new TimeoutException());

            await Assert.ThrowsAsync<TimeoutException>(
                () => CriarDeleteHandler().HandleAsync(new DeleteTipoManutencaoCommand(1)));
        }

        [Fact]
        public async Task GetAll_DeveEscoparNaEmpresaERepassarApenasAtivos()
        {
            _repository.GetAllAsync(Arg.Any<int>(), Arg.Any<bool>()).Returns([NovoTipo(), NovoTipo(2, "Alinhamento", null)]);

            var resposta = await new GetAllTiposManutencaoHandler(_repository, _currentUser,
                NullLogger<GetAllTiposManutencaoHandler>.Instance).HandleAsync(new GetAllTiposManutencaoQuery(ApenasAtivos: true));

            await _repository.Received(1).GetAllAsync(1, true);
            Assert.Equal(2, resposta.Count());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task GetById_DeveDevolverOTipoDaEmpresaOuNull(bool existe)
        {
            _repository.GetByIdAsync(7, 1).Returns(existe ? NovoTipo(7) : null);

            var resposta = await new GetTipoManutencaoByIdHandler(_repository, _currentUser,
                NullLogger<GetTipoManutencaoByIdHandler>.Instance).HandleAsync(new GetTipoManutencaoByIdQuery(7));

            Assert.Equal(existe, resposta is not null);
        }
    }
}
