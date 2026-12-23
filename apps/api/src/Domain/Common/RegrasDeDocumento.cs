namespace Frota360.Domain.Common
{
    public static class RegrasDeDocumento
    {
        /// <summary>Espelhada em <c>FAIXA_AVISO_DOCUMENTO</c> (<c>apps/web/src/lib/documento.ts</c>) — mexeu numa, mexa na outra.</summary>
        public const int FaixaAvisoDias = 30;

        /// <summary>Teto de itens em <c>ResumoDocumentosResponse.Urgentes</c>; as contagens não são limitadas.</summary>
        public const int LimiteUrgentes = 5;
    }
}
