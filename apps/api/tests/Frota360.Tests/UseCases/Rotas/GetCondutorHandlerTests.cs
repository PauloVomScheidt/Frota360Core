using Frota360.Application.DTOs.Rota.Request;
using Frota360.Application.DTOs.Rota.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Rotas.Queries.GetCondutor;
using Frota360.Application.UseCases.Rotas.Validator;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Frota360.Tests.UseCases.Rotas
{
    public class GetCondutorHandlerTests
    {
        private static readonly DateTime Momento = new(2026, 12, 10, 14, 30, 0);

        private readonly IRotaRepository _repository = Substitute.For<IRotaRepository>();
        private readonly IVeiculoRepository _veiculoRepository = Substitute.For<IVeiculoRepository>();
        private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

        public GetCondutorHandlerTests()
        {
            _currentUser.EmpresaId.Returns(1);
            _veiculoRepository.GetByIdAsync(5, 1).Returns(new Veiculo { Id = 5, EmpresaId = 1 });
        }

        private static Rota NovaRota(DateTime inicio, DateTime? fim, int id = 1) => new()
        {
            Id = id,
            EmpresaId = 1,
            CodigoVeiculo = 5,
            DataInicio = inicio,
            DataFim = fim,
            Ativo = fim is null,
            Motorista = new Usuario { Nome = "João da Silva" }
        };

        private Task<CondutorNoMomentoResponse> Consultar(params Rota[] rotas)
        {
            _repository.ListarNoMomentoAsync(1, 5, Momento).Returns(rotas);
            return new GetCondutorHandler(_repository, _veiculoRepository, _currentUser, NullLogger<GetCondutorHandler>.Instance)
                .HandleAsync(new GetCondutorQuery(new ConsultarCondutorRequest { VeiculoId = 5, Momento = Momento }));
        }

        [Fact]
        public async Task Condutor_ComUmaRotaComHora_DeveConfirmar()
        {
            var resposta = await Consultar(NovaRota(Momento.AddHours(-2), Momento.AddHours(1)));

            Assert.Equal("Confirmado", resposta.Situacao);
            Assert.Equal("João da Silva", Assert.Single(resposta.Rotas).NomeMotorista);
            await _repository.DidNotReceive().GetAnteriorAoMomentoAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<DateTime>());
        }

        [Fact]
        public async Task Condutor_ComRotaAindaAberta_DeveConfirmar()
            => Assert.Equal("Confirmado", (await Consultar(NovaRota(Momento.AddHours(-2), null))).Situacao);

        [Fact]
        public async Task Condutor_ComInicioOuFimSemHoraNoDiaConsultado_DeveSerPossivel()
        {
            Assert.Equal("Possivel", (await Consultar(NovaRota(Momento.Date, Momento.AddHours(1)))).Situacao);
            Assert.Equal("Possivel", (await Consultar(NovaRota(Momento.AddHours(-2), Momento.Date))).Situacao);
        }

        [Fact]
        public async Task Condutor_NoMeioDeViagemDeVariosDiasSemHora_DeveConfirmar()
            => Assert.Equal("Confirmado", (await Consultar(NovaRota(Momento.Date.AddDays(-1), Momento.Date.AddDays(1)))).Situacao);

        [Fact]
        public async Task Condutor_ComMaisDeUmaRota_DeveListarTodasComoPossiveis()
        {
            var resposta = await Consultar(
                NovaRota(Momento.AddHours(-2), Momento.AddHours(1), id: 1),
                NovaRota(Momento.Date, Momento.Date, id: 2));

            Assert.Equal("Possivel", resposta.Situacao);
            Assert.Equal([1, 2], resposta.Rotas.Select(r => r.Id));
        }

        [Fact]
        public async Task Condutor_SemRota_DeveTrazerAsVizinhas()
        {
            _repository.GetAnteriorAoMomentoAsync(1, 5, Momento).Returns(NovaRota(Momento.AddDays(-2), Momento.AddDays(-1), id: 8));
            _repository.GetSeguinteAoMomentoAsync(1, 5, Momento).Returns(NovaRota(Momento.AddDays(1), null, id: 9));

            var resposta = await Consultar();

            Assert.Equal("SemRegistro", resposta.Situacao);
            Assert.Empty(resposta.Rotas);
            Assert.Equal(8, resposta.Anterior?.Id);
            Assert.Equal(9, resposta.Seguinte?.Id);
        }

        [Fact]
        public async Task Condutor_DeVeiculoDeOutraEmpresa_DeveRecusarSemConsultarRotas()
        {
            _veiculoRepository.GetByIdAsync(5, 1).Returns((Veiculo?)null);

            await Assert.ThrowsAsync<InvalidOperationException>(() => Consultar());
            await _repository.DidNotReceive().ListarNoMomentoAsync(1, 5, Momento);
        }

        [Fact]
        public void Validator_DeveExigirVeiculoEMomentoQueJaPassou()
        {
            bool Valido(int veiculoId, DateTime momento) =>
                new ConsultarCondutorValidator().Validate(new ConsultarCondutorRequest { VeiculoId = veiculoId, Momento = momento }).IsValid;

            Assert.True(Valido(5, DateTime.Now));
            Assert.False(Valido(0, DateTime.Now));
            Assert.False(Valido(5, default));
            Assert.False(Valido(5, DateTime.Now.AddHours(1)));
        }
    }
}
