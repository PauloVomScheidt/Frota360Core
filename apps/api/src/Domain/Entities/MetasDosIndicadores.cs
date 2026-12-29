namespace Frota360.Domain.Entities
{
    /// <summary>Em %. Manutenção e uso são o mínimo desejado; os outros três, o máximo tolerado.</summary>
    public class MetasDosIndicadores
    {
        public int ManutencaoNoPrazo { get; set; } = 90;
        public int KmSemRota { get; set; } = 5;
        public int PrecoDoCombustivel { get; set; } = 3;
        public int UsoDaFrota { get; set; } = 70;
        public int CustoPorKm { get; set; } = 20;
    }
}
