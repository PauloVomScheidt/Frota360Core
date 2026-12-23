namespace Frota360.Application.DTOs.Documento.Request
{
    public class CreateDocumentoRequest
    {
        /// <summary>Um nome de <c>TipoDocumento</c>: <c>Licenciamento</c>, <c>Seguro</c>, <c>Cnh</c> ou <c>Outro</c>.</summary>
        public string Tipo { get; set; } = string.Empty;

        public int? VeiculoId { get; set; }
        public int? MotoristaId { get; set; }
        public string? Descricao { get; set; }
        public DateTime DataVencimento { get; set; }
    }
}
