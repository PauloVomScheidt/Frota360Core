namespace Frota360.Application.DTOs.Indicador.Request
{
    /// <summary>Todas em %, de 1 a 100.</summary>
    public class AlterarMetasRequest
    {
        public int ManutencaoNoPrazo { get; set; }
        public int KmSemRota { get; set; }
        public int PrecoDoCombustivel { get; set; }
        public int UsoDaFrota { get; set; }
        public int CustoPorKm { get; set; }
    }
}
