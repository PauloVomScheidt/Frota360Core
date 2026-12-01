using System.Net;
using Frota360.Domain.Common;
using Frota360.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Frota360.Api.Tests.Services
{
    public class EmailServicesTests
    {
        private static readonly CorpoDeEmail Corpo = new("<p>Olá</p>", "Olá");

        private static ResendEmailService Resend(HttpFalso http, string? replyTo = null)
        {
            var configuracao = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Resend:ApiKey"] = "re_teste",
                ["Resend:From"] = "nao-responda@frota360app.com.br",
                ["Resend:ReplyTo"] = replyTo,
            }).Build();
            return new ResendEmailService(new HttpClient(http), configuracao, NullLogger<ResendEmailService>.Instance);
        }

        [Fact]
        public async Task Resend_DeveAutenticarEEnviarRemetenteComNomeDeExibicao()
        {
            var http = HttpFalso.Respondendo(HttpStatusCode.OK);

            await Resend(http).EnviarAsync("fulano@empresa.com", "Convite", Corpo);

            Assert.Equal("Bearer", http.Recebida!.Headers.Authorization!.Scheme);
            Assert.Equal("re_teste", http.Recebida.Headers.Authorization.Parameter);
            Assert.Contains("Frota360 \\u003Cnao-responda@frota360app.com.br\\u003E", http.CorpoRecebido);
            Assert.DoesNotContain("reply_to", http.CorpoRecebido);
        }

        [Fact]
        public async Task Resend_ComReplyToConfigurado_DeveIncluirOCampo()
        {
            var http = HttpFalso.Respondendo(HttpStatusCode.OK);

            await Resend(http, replyTo: "contato@frota360app.com.br").EnviarAsync("fulano@empresa.com", "Convite", Corpo);

            Assert.Contains("\"reply_to\":\"contato@frota360app.com.br\"", http.CorpoRecebido);
        }

        [Fact]
        public async Task Resend_RespostaDeErro_DeveLancarComMensagemAoUsuario()
        {
            var http = HttpFalso.Respondendo(HttpStatusCode.UnprocessableEntity, "domínio não verificado");

            var erro = await Assert.ThrowsAsync<InvalidOperationException>(
                () => Resend(http).EnviarAsync("fulano@empresa.com", "Convite", Corpo));

            Assert.Equal("Não foi possível enviar o e-mail. Tente novamente mais tarde.", erro.Message);
        }

        [Fact]
        public async Task LogEmail_NaoEnviaNadaEConclui()
        {
            var tarefa = new LogEmailService(NullLogger<LogEmailService>.Instance)
                .EnviarAsync("fulano@empresa.com", "Convite", Corpo);

            await tarefa;
            Assert.True(tarefa.IsCompletedSuccessfully);
        }
    }
}
