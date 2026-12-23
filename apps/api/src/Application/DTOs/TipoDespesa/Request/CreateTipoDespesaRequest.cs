namespace Frota360.Application.DTOs.TipoDespesa.Request
{
    public class CreateTipoDespesaRequest
    {
        public string Nome { get; set; } = string.Empty;
        public bool ExigeMotorista { get; set; }
    }
}
