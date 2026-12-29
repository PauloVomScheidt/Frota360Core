namespace Frota360.Application.DTOs.Indicador.Response
{
    public class CustoPorKmResponse : IndicadorResponse
    {
        /// <summary>Veículos que passam da média da categoria em mais do que a meta. Nulo sem nenhum comparado.</summary>
        public int? Acima { get; set; }

        public int? AcimaMesAnterior { get; set; }
        public int Comparados { get; set; }

        /// <summary>Veículos ativos sem categoria: ficam fora da comparação.</summary>
        public int SemCategoria { get; set; }

        /// <summary>Do mais acima da média para o mais abaixo; os sem comparação no fim.</summary>
        public IReadOnlyList<CustoPorKmDoVeiculoResponse> Veiculos { get; set; } = [];
    }

    public class CustoPorKmDoVeiculoResponse
    {
        public int VeiculoId { get; set; }
        public string VeiculoNome { get; set; } = string.Empty;
        public string VeiculoPlaca { get; set; } = string.Empty;
        public string CategoriaNome { get; set; } = string.Empty;
        public decimal Custo { get; set; }
        public int Km { get; set; }
        public decimal CustoPorKm { get; set; }

        /// <summary>Nula quando é o único da categoria com custo e km no período.</summary>
        public decimal? MediaDaCategoria { get; set; }

        /// <summary>Em %, sobre a média da categoria; negativa quando custa menos.</summary>
        public decimal? Diferenca { get; set; }

        public bool Acima { get; set; }
    }
}
