using Frota360.Api.Services;
using Frota360.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Frota360.Api.Tests.Services
{
    public class ResumoSemanalWorkerTests
    {
        private static readonly DateTime SegundaAs9 = new(2026, 12, 28, 9, 10, 0);
        private readonly IResumoSemanalService _servico = Substitute.For<IResumoSemanalService>();

        private Task VerificarAsync(DateTime agora)
        {
            var provedor = new ServiceCollection().AddScoped(_ => _servico).BuildServiceProvider();
            return new ResumoSemanalWorker(provedor.GetRequiredService<IServiceScopeFactory>(), NullLogger<ResumoSemanalWorker>.Instance)
                .VerificarAsync(agora, CancellationToken.None);
        }

        [Theory]
        [InlineData(27, 9, false)]
        [InlineData(28, 6, false)]
        [InlineData(28, 7, true)]
        [InlineData(28, 23, true)]
        [InlineData(29, 7, false)]
        public void EhHoraDeEnviar_SoNaSegundaAPartirDas7(int dia, int hora, bool esperado)
            => Assert.Equal(esperado, ResumoSemanalWorker.EhHoraDeEnviar(new DateTime(2026, 12, dia, hora, 59, 0)));

        [Fact]
        public async Task Verificar_NaHora_DeveEnviarComADataDaSegunda()
        {
            await VerificarAsync(SegundaAs9);

            await _servico.Received(1).EnviarPendentesAsync(SegundaAs9.Date, Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task Verificar_ForaDaHora_NaoDeveChamarOServico()
        {
            await VerificarAsync(SegundaAs9.AddDays(1));

            Assert.Empty(_servico.ReceivedCalls());
        }

        [Fact]
        public async Task Verificar_ComErro_NaoDeveDerrubarAApi()
        {
            _servico.EnviarPendentesAsync(default, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("banco fora"));

            Assert.Null(await Record.ExceptionAsync(() => VerificarAsync(SegundaAs9)));
        }

        [Theory]
        [InlineData(null, true, true)]
        [InlineData(null, false, false)]
        [InlineData("", true, true)]
        [InlineData("false", true, false)]
        [InlineData("true", false, true)]
        public void AddResumoSemanal_SoLigaEmProducao_SalvoConfiguracao(string? habilitado, bool producao, bool ligado)
        {
            var configuracao = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["ResumoSemanal:Habilitado"] = habilitado }).Build();

            var servicos = new ServiceCollection().AddResumoSemanal(configuracao, producao);

            Assert.Equal(ligado, servicos.Any(d => d.ServiceType == typeof(IHostedService)));
        }
    }
}
