namespace Frota360.Application.DTOs.Documento.Request
{
    /// <summary>Tipo e dono não mudam: documento lançado no lugar errado é excluído e cadastrado de novo.</summary>
    public class UpdateDocumentoRequest
    {
        public string? Descricao { get; set; }
        public DateTime DataVencimento { get; set; }
    }
}
