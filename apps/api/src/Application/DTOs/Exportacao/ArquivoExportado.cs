namespace Frota360.Application.DTOs.Exportacao
{
    public sealed record ArquivoExportado(string Nome, byte[] Conteudo)
    {
        public const string TipoDeConteudo = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    }
}
