using System.Net;

namespace Frota360.Api.Tests.Services
{
    /// <summary>
    /// Responde no lugar da rede e guarda a última requisição, para os clientes de serviços
    /// externos (Google Routes, Resend) serem testados sem chamada real — que seria cobrada.
    /// </summary>
    internal sealed class HttpFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? Recebida { get; private set; }
        public string? CorpoRecebido { get; private set; }

        public static HttpFalso Respondendo(HttpStatusCode status, string corpo = "") =>
            new(_ => new HttpResponseMessage(status) { Content = new StringContent(corpo) });

        public static HttpFalso Lancando(Exception excecao) => new(_ => throw excecao);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Recebida = request;
            CorpoRecebido = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return responder(request);
        }
    }
}
