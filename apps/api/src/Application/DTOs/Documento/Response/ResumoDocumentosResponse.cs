namespace Frota360.Application.DTOs.Documento.Response
{
    public class ResumoDocumentosResponse
    {
        public int Vencidos { get; set; }

        /// <summary>Ainda válidos, a até <c>RegrasDeDocumento.FaixaAvisoDias</c> do vencimento.</summary>
        public int Vencendo { get; set; }

        /// <summary>Do vencido há mais tempo ao que vence por último.</summary>
        public IEnumerable<DocumentoResponse> Urgentes { get; set; } = [];
    }
}
