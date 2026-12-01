using System.Net;
using Frota360.Domain.Common;
using Frota360.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Frota360.Api.Tests.Services
{
    /// <summary>
    /// O contrato do cliente é nunca propagar exceção: toda falha da Google vira
    /// <see cref="ResultadoCalculoRota.Falha"/> com um motivo, e a tela segue sem o traçado.
    /// </summary>
    public class GoogleRoutesClientTests
    {
        private static readonly Coordenada Joinville = new(-26.3045m, -48.8487m);
        private static readonly Coordenada Blumenau = new(-26.9194m, -49.0661m);

        private static GoogleRoutesClient Cliente(HttpFalso http, string apiKey = "chave-teste") =>
            new(new HttpClient(http), new GoogleRoutesSettings(apiKey), NullLogger<GoogleRoutesClient>.Instance);

        [Fact]
        public async Task Calcular_RespostaValida_DeveDevolverDistanciaDuracaoArredondadaEPolyline()
        {
            var http = HttpFalso.Respondendo(HttpStatusCode.OK,
                """{"routes":[{"distanceMeters":98765,"duration":"4321.5s","polyline":{"encodedPolyline":"abc123"}}]}""");

            var resultado = await Cliente(http).CalcularAsync(Joinville, Blumenau);

            Assert.True(resultado.Sucesso);
            Assert.Equal(98765, resultado.DistanciaMetros);
            Assert.Equal(4322, resultado.DuracaoEstimadaSegundos);
            Assert.Equal("abc123", resultado.PolylineCodificada);
        }

        [Fact]
        public async Task Calcular_DeveEnviarChaveEMascaraDaFaixaMaisBarata()
        {
            var http = HttpFalso.Respondendo(HttpStatusCode.OK, """{"routes":[]}""");

            await Cliente(http).CalcularAsync(Joinville, Blumenau);

            Assert.Equal("chave-teste", http.Recebida!.Headers.GetValues("X-Goog-Api-Key").Single());
            Assert.Equal("routes.duration,routes.distanceMeters,routes.polyline.encodedPolyline",
                http.Recebida.Headers.GetValues("X-Goog-FieldMask").Single());
            Assert.Contains("TRAFFIC_UNAWARE", http.CorpoRecebido);
        }

        [Fact]
        public async Task Calcular_SemChave_NaoChamaARede()
        {
            var http = HttpFalso.Respondendo(HttpStatusCode.OK);

            var resultado = await Cliente(http, apiKey: " ").CalcularAsync(Joinville, Blumenau);

            Assert.False(resultado.Sucesso);
            Assert.Null(http.Recebida);
        }

        private static readonly Dictionary<string, Func<HttpFalso>> Respostas = new()
        {
            ["erro HTTP"] = () => HttpFalso.Respondendo(HttpStatusCode.Forbidden, "API key inválida"),
            ["sem trajeto"] = () => HttpFalso.Respondendo(HttpStatusCode.OK, """{"routes":[]}"""),
            ["duração sem sufixo"] = () => HttpFalso.Respondendo(HttpStatusCode.OK, """{"routes":[{"distanceMeters":10,"duration":"60"}]}"""),
            ["duração não numérica"] = () => HttpFalso.Respondendo(HttpStatusCode.OK, """{"routes":[{"distanceMeters":10,"duration":"xs"}]}"""),
            ["JSON quebrado"] = () => HttpFalso.Respondendo(HttpStatusCode.OK, "{nao é json"),
            ["rede fora"] = () => HttpFalso.Lancando(new HttpRequestException("sem rota")),
            ["timeout"] = () => HttpFalso.Lancando(new TaskCanceledException("timeout")),
        };

        public static TheoryData<string, string> Falhas => new()
        {
            { "erro HTTP", "Routes API respondeu 403." },
            { "sem trajeto", "Nenhum trajeto encontrado entre os pontos informados." },
            { "duração sem sufixo", "Duração em formato inesperado na resposta da Routes API." },
            { "duração não numérica", "Duração em formato inesperado na resposta da Routes API." },
            { "JSON quebrado", "Resposta da Routes API em formato inesperado." },
            { "rede fora", "Falha de rede ao consultar a Routes API." },
            { "timeout", "Tempo esgotado ao consultar a Routes API." },
        };

        [Theory]
        [MemberData(nameof(Falhas))]
        public async Task Calcular_Falha_DeveVirarResultadoComMotivoSemPropagar(string caso, string motivo)
        {
            var resultado = await Cliente(Respostas[caso]()).CalcularAsync(Joinville, Blumenau);

            Assert.False(resultado.Sucesso, caso);
            Assert.Equal(motivo, resultado.Motivo);
        }
    }
}
