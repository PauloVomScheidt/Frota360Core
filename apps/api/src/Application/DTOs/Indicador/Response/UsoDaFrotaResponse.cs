namespace Frota360.Application.DTOs.Indicador.Response
{
    public class UsoDaFrotaResponse : IndicadorPercentualResponse
    {
        /// <summary>Somados de todos os veículos.</summary>
        public int DiasComRota { get; set; }

        /// <summary>De segunda a sexta, somados de todos os veículos.</summary>
        public int DiasUteis { get; set; }

        /// <summary>Do menos usado para o mais usado.</summary>
        public IReadOnlyList<UsoDoVeiculoResponse> Veiculos { get; set; } = [];
    }

    public class UsoDoVeiculoResponse
    {
        public int VeiculoId { get; set; }
        public string VeiculoNome { get; set; } = string.Empty;
        public string VeiculoPlaca { get; set; } = string.Empty;
        public int DiasComRota { get; set; }
        public int DiasUteis { get; set; }
        public decimal? Percentual { get; set; }
    }
}
