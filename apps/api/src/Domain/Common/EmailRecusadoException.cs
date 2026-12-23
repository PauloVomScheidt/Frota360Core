namespace Frota360.Domain.Common
{
    /// <summary>O provedor respondeu que não vai entregar. Timeout e queda de rede não entram aqui: neles o envio pode ter ocorrido.</summary>
    public sealed class EmailRecusadoException()
        : InvalidOperationException("Não foi possível enviar o e-mail. Tente novamente mais tarde.");
}
