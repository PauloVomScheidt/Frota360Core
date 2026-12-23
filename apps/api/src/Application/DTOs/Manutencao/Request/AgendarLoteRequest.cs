namespace Frota360.Application.DTOs.Manutencao.Request
{
    public class AgendarLoteRequest
    {
        public int TipoManutencaoId { get; set; }
        public DateTime? DataPrevista { get; set; }
        public string? Observacao { get; set; }
        public List<AgendamentoDoLoteRequest> Itens { get; set; } = [];
    }

    public class AgendamentoDoLoteRequest
    {
        public int VeiculoId { get; set; }
        public int? QuilometragemPrevista { get; set; }
    }
}
