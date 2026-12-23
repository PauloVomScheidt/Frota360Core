namespace Frota360.Application.DTOs.Manutencao.Request
{
    public class ConcluirManutencaoRequest
    {
        public int QuilometragemRealizada { get; set; }
        public DateTime DataRealizacao { get; set; }
        public decimal? Custo { get; set; }
        public string? Observacao { get; set; }

        /// <summary>
        /// Quando preenchida, a conclusão já agenda a próxima do mesmo tipo e veículo. Nula, só
        /// conclui. A correção da conclusão ignora este campo.
        /// </summary>
        public ProximaManutencaoRequest? Proxima { get; set; }
    }

    public class ProximaManutencaoRequest
    {
        public int? QuilometragemPrevista { get; set; }
        public DateTime? DataPrevista { get; set; }
    }
}
