namespace Frota360.Application.DTOs.Conferencia
{
    public class PontoAConferirResponse
    {
        /// <summary>Um nome de <c>TipoDePontoAConferir</c>.</summary>
        public string Tipo { get; set; } = string.Empty;

        public int Quantidade { get; set; }

        /// <summary>O que falta e o que isso faz com o número.</summary>
        public string Texto { get; set; } = string.Empty;
    }
}
