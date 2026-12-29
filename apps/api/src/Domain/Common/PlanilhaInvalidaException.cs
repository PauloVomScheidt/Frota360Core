namespace Frota360.Domain.Common
{
    public sealed class PlanilhaInvalidaException(string mensagem) : InvalidOperationException(mensagem)
    {
        public static PlanilhaInvalidaException NaoReconhecida() =>
            new("Não foi possível ler o arquivo. Envie uma planilha .xlsx, sem senha e sem macros.");
    }
}
