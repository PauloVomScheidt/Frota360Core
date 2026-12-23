using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Frota360.Api.Controllers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging;

namespace Frota360.Api.Tests
{
    public class LimiteDeRequisicoesTests : IAsyncLifetime
    {
        private const string CabecalhoDeIp = "X-Ip-De-Teste";
        private const string Login = "/login";
        private const string Refresh = "/refresh";
        private const string IpA = "203.0.113.10";
        private const string IpB = "203.0.113.20";

        private WebApplication _app = null!;
        private HttpClient _cliente = null!;

        public async Task InitializeAsync()
        {
            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.Configuration["AllowedHosts"] = "*";
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddLimiteDeRequisicoes();

            _app = builder.Build();
            _app.Use((context, next) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers[CabecalhoDeIp].ToString());
                return next();
            });
            _app.UseRouting();
            _app.UseRateLimiter();
            _app.MapPost(Login, () => Results.Ok()).RequireRateLimiting(LimiteDeRequisicoes.Autenticacao);
            _app.MapPost(Refresh, () => Results.Ok()).RequireRateLimiting(LimiteDeRequisicoes.Refresh);

            await _app.StartAsync();
            _cliente = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
        }

        public async Task DisposeAsync()
        {
            _cliente.Dispose();
            await _app.DisposeAsync();
        }

        private async Task<HttpResponseMessage> Chamar(string rota, string ip)
        {
            using var requisicao = new HttpRequestMessage(HttpMethod.Post, rota);
            requisicao.Headers.Add(CabecalhoDeIp, ip);
            return await _cliente.SendAsync(requisicao);
        }

        private async Task Esgotar(string rota, string ip, int limite)
        {
            for (var i = 0; i < limite; i++)
            {
                using var resposta = await Chamar(rota, ip);
                Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            }
        }

        [Fact]
        public async Task Login_LimiteEsgotadoPorUmIp_NaoDeveAfetarOutro()
        {
            await Esgotar(Login, IpA, 10);

            using var barrada = await Chamar(Login, IpA);
            using var deOutroIp = await Chamar(Login, IpB);

            Assert.Equal(HttpStatusCode.TooManyRequests, barrada.StatusCode);
            Assert.Equal(HttpStatusCode.OK, deOutroIp.StatusCode);
        }

        [Fact]
        public async Task Login_AcimaDoLimite_DeveResponder429NoEnvelope()
        {
            await Esgotar(Login, IpA, 10);

            using var resposta = await Chamar(Login, IpA);
            var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.TooManyRequests, resposta.StatusCode);
            Assert.Equal("application/json", resposta.Content.Headers.ContentType?.MediaType);
            Assert.False(corpo.GetProperty("sucesso").GetBoolean());
            Assert.Equal("Muitas requisições. Tente novamente em instantes.", corpo.GetProperty("mensagem").GetString());
            Assert.Equal(JsonValueKind.Null, corpo.GetProperty("dados").ValueKind);
            Assert.True(corpo.TryGetProperty("erros", out _));
        }

        [Fact]
        public async Task Refresh_DeveTerLimiteProprioSemConsumirODoLogin()
        {
            await Esgotar(Refresh, IpA, 30);

            using var refreshBarrado = await Chamar(Refresh, IpA);
            using var login = await Chamar(Login, IpA);

            Assert.Equal(HttpStatusCode.TooManyRequests, refreshBarrado.StatusCode);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        [Theory]
        [InlineData(typeof(AuthController), nameof(AuthController.Login), LimiteDeRequisicoes.Autenticacao)]
        [InlineData(typeof(AuthController), nameof(AuthController.Refresh), LimiteDeRequisicoes.Refresh)]
        [InlineData(typeof(AuthController), nameof(AuthController.EsqueciSenha), LimiteDeRequisicoes.Autenticacao)]
        [InlineData(typeof(AuthController), nameof(AuthController.RedefinirSenha), LimiteDeRequisicoes.Autenticacao)]
        [InlineData(typeof(AuthController), nameof(AuthController.AlterarSenha), LimiteDeRequisicoes.Autenticacao)]
        [InlineData(typeof(ConviteController), nameof(ConviteController.Consultar), LimiteDeRequisicoes.Autenticacao)]
        [InlineData(typeof(ConviteController), nameof(ConviteController.Aceitar), LimiteDeRequisicoes.Autenticacao)]
        [InlineData(typeof(BackofficeController), nameof(BackofficeController.ProvisionarEmpresa), LimiteDeRequisicoes.Autenticacao)]
        public void Endpoint_DeveUsarAPoliticaEsperada(Type controller, string acao, string politica)
        {
            var atributo = controller.GetMethod(acao)!.GetCustomAttribute<EnableRateLimitingAttribute>();

            Assert.Equal(politica, atributo?.PolicyName);
        }
    }
}
