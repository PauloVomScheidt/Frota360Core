namespace Frota360.Application.DTOs.Indicador.Response
{
    public class ManutencaoNoPrazoResponse : IndicadorPercentualResponse
    {
        public int NoPrazo { get; set; }
        public int Total { get; set; }
        public IReadOnlyList<ManutencaoMedidaResponse> Manutencoes { get; set; } = [];
    }

    public class ManutencaoMedidaResponse
    {
        public int Id { get; set; }
        public int VeiculoId { get; set; }
        public string VeiculoNome { get; set; } = string.Empty;
        public string VeiculoPlaca { get; set; } = string.Empty;
        public string TipoManutencaoNome { get; set; } = string.Empty;

        /// <summary>Um nome de <c>SituacaoNoPrazo</c>.</summary>
        public string Situacao { get; set; } = string.Empty;

        public int? QuilometragemPrevista { get; set; }
        public DateTime? DataPrevista { get; set; }

        /// <summary>O km em que foi feita ou, na atrasada, o do veículo no fim do mês.</summary>
        public int? Quilometragem { get; set; }

        /// <summary>Nula na atrasada, mesmo que tenha sido feita depois do mês medido.</summary>
        public DateTime? DataRealizacao { get; set; }
    }
}
