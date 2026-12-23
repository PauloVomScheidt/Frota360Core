namespace Frota360.Application.DTOs.Manutencao.Response
{
    public class PreviaDoLoteResponse
    {
        public int VeiculoId { get; set; }
        public UltimaManutencaoResponse? Ultima { get; set; }

        /// <summary>Pendentes do tipo no veículo, da que vence primeiro para a última.</summary>
        public List<PendenteDoLoteResponse> Pendentes { get; set; } = [];
    }

    public class PendenteDoLoteResponse
    {
        public int Id { get; set; }
        public int? QuilometragemPrevista { get; set; }
        public DateTime? DataPrevista { get; set; }
    }
}
