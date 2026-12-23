using Frota360.Application.Common;
using Frota360.Application.Services;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Frota360.Tests.Services
{
    public class ResumoSemanalServiceTests
    {
        private static readonly DateTime Segunda = new(2026, 12, 28);

        private readonly IEmpresaRepository _empresas = Substitute.For<IEmpresaRepository>();
        private readonly IEnvioResumoSemanalRepository _envios = Substitute.For<IEnvioResumoSemanalRepository>();
        private readonly IManutencaoRepository _manutencoes = Substitute.For<IManutencaoRepository>();
        private readonly IDocumentoRepository _documentos = Substitute.For<IDocumentoRepository>();
        private readonly IEmailService _email = Substitute.For<IEmailService>();

        public ResumoSemanalServiceTests()
        {
            _empresas.ListarAtivasAsync().Returns([Empresa(1)]);
            _envios.ListarDestinatariosAsync(Arg.Any<int>(), Segunda).Returns(ci => [Usuario(ci.Arg<int>() * 10)]);
            _envios.ReservarAsync(Arg.Any<int>(), Segunda).Returns(true);
            _manutencoes.ListarPendentesAsync(Arg.Any<int>()).Returns([Pendente(kmPrevisto: 49_000)]);
            _documentos.ListarAsync(Arg.Any<int>()).Returns([]);
        }

        private static Empresa Empresa(int id) => new() { Id = id, Nome = $"Empresa {id}" };

        private static Usuario Usuario(int id) => new() { Id = id, Nome = "Ana", Email = $"u{id}@teste.com", Role = Roles.Admin };

        private static Manutencao Pendente(int kmPrevisto) => new()
        {
            QuilometragemPrevista = kmPrevisto,
            Status = StatusManutencao.Pendente,
            Veiculo = new Veiculo { NomeVeiculo = "Strada", Placa = "ABC1D23", Quilometragem = 50_000 },
            Tipo = new TipoManutencao { Nome = "Troca de óleo" }
        };

        private Task EnviarAsync() => new ResumoSemanalService(_empresas, _envios, _manutencoes, _documentos, _email,
            new FrontendSettings("https://app.teste/"), NullLogger<ResumoSemanalService>.Instance).EnviarPendentesAsync(Segunda);

        private Task Recebeu(int vezes, string para) =>
            _email.Received(vezes).EnviarAsync(para, Arg.Any<string>(), Arg.Any<CorpoDeEmail>());

        [Fact]
        public async Task ComPendencia_DeveReservarAntesDeEnviar()
        {
            await EnviarAsync();

            Received.InOrder(() =>
            {
                _envios.ReservarAsync(10, Segunda);
                _email.EnviarAsync("u10@teste.com", "Frota360: 1 manutenção atrasada", Arg.Any<CorpoDeEmail>());
            });
        }

        [Fact]
        public async Task SemPendencia_DeveReservarASemanaSemEnviar()
        {
            _manutencoes.ListarPendentesAsync(1).Returns([Pendente(kmPrevisto: 80_000)]);

            await EnviarAsync();

            await _envios.Received(1).ReservarAsync(10, Segunda);
            Assert.Empty(_email.ReceivedCalls());
        }

        [Fact]
        public async Task SoComDocumentoVencendo_DeveEnviar()
        {
            _manutencoes.ListarPendentesAsync(1).Returns([]);
            _documentos.ListarAsync(1).Returns([new Documento
            {
                Tipo = TipoDocumento.Seguro,
                DataVencimento = DateTime.Now.Date.AddDays(3),
                Veiculo = new Veiculo { Ativo = true }
            }]);

            await EnviarAsync();

            await _email.Received(1).EnviarAsync("u10@teste.com", "Frota360: 1 documento vencendo", Arg.Any<CorpoDeEmail>());
        }

        [Fact]
        public async Task JaReservado_NaoDeveEnviar()
        {
            _envios.ReservarAsync(10, Segunda).Returns(false);

            await EnviarAsync();

            Assert.Empty(_email.ReceivedCalls());
        }

        [Fact]
        public async Task SemDestinatario_NaoDeveConsultarAsManutencoes()
        {
            _envios.ListarDestinatariosAsync(1, Segunda).Returns([]);

            await EnviarAsync();

            Assert.Empty(_manutencoes.ReceivedCalls());
        }

        [Fact]
        public async Task Recusado_DeveLiberarParaTentarDeNovo_ESeguirComOsDemais()
        {
            _envios.ListarDestinatariosAsync(1, Segunda).Returns([Usuario(10), Usuario(11)]);
            _email.EnviarAsync("u10@teste.com", Arg.Any<string>(), Arg.Any<CorpoDeEmail>()).ThrowsAsync(new EmailRecusadoException());

            await EnviarAsync();

            await _envios.Received(1).LiberarAsync(10, Segunda);
            await _envios.DidNotReceive().LiberarAsync(11, Segunda);
            await Recebeu(1, "u11@teste.com");
        }

        [Fact]
        public async Task SemResposta_NaoDeveLiberar_PorqueOEmailPodeTerSaido()
        {
            _email.EnviarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CorpoDeEmail>()).ThrowsAsync(new TaskCanceledException());

            await EnviarAsync();

            await _envios.DidNotReceive().LiberarAsync(Arg.Any<int>(), Arg.Any<DateTime>());
        }

        [Fact]
        public async Task ErroNumaEmpresa_NaoDeveImpedirAsOutras()
        {
            _empresas.ListarAtivasAsync().Returns([Empresa(1), Empresa(2)]);
            _manutencoes.ListarPendentesAsync(1).ThrowsAsync(new TimeoutException());

            await EnviarAsync();

            await Recebeu(0, "u10@teste.com");
            await Recebeu(1, "u20@teste.com");
        }
    }
}
