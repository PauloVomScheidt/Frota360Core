namespace Frota360.Application.DTOs.Importacao.Request
{
    public class ImportarPlanilhaRequest
    {
        /// <summary>O .xlsx em base64. Vai em JSON, e não em multipart, para exigir preflight de CORS.</summary>
        public byte[] Arquivo { get; set; } = [];
    }
}
