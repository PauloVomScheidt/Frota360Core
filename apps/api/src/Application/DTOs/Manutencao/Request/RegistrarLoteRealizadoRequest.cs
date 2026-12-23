namespace Frota360.Application.DTOs.Manutencao.Request
{
    public class RegistrarLoteRealizadoRequest
    {
        public int TipoManutencaoId { get; set; }
        public DateTime DataRealizacao { get; set; }

        /// <summary>Total da nota. O custo de cada veículo é calculado no servidor (RN28).</summary>
        public decimal? ValorTotal { get; set; }

        public string? Observacao { get; set; }
        public List<RealizadaDoLoteRequest> Itens { get; set; } = [];
    }

    public class RealizadaDoLoteRequest
    {
        public int VeiculoId { get; set; }
        public int QuilometragemRealizada { get; set; }

        /// <summary>Pendente que esta execução conclui. Nula, a manutenção nasce já realizada.</summary>
        public int? ManutencaoId { get; set; }

        public ProximaManutencaoRequest? Proxima { get; set; }
    }
}
