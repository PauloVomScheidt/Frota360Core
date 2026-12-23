namespace Frota360.Application.DTOs.Documento.Response
{
    public class DocumentoResponse
    {
        public int Id { get; set; }
        public string Tipo { get; set; } = string.Empty;
        public int? VeiculoId { get; set; }
        public string? VeiculoNome { get; set; }
        public string? VeiculoPlaca { get; set; }
        public int? MotoristaId { get; set; }
        public string? MotoristaNome { get; set; }
        public string? Descricao { get; set; }
        public DateTime DataVencimento { get; set; }

        /// <summary>Zero no dia do vencimento, em que o documento ainda vale; negativo depois dele.</summary>
        public int DiasRestantes { get; set; }

        /// <summary>Um nome de <c>SituacaoDoDocumento</c>.</summary>
        public string Situacao { get; set; } = string.Empty;

        public DateTime DataInclusao { get; set; }
    }
}
