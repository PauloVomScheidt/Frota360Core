namespace Frota360.Application.DTOs.Indicador.Request
{
    /// <summary>Sem ano e mês, vale o mês corrente.</summary>
    public class ConsultarIndicadorRequest
    {
        public int? Ano { get; set; }
        public int? Mes { get; set; }
    }
}
