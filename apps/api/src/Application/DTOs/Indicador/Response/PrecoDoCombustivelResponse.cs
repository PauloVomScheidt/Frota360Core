namespace Frota360.Application.DTOs.Indicador.Response
{
    public class PrecoDoCombustivelResponse : IndicadorPercentualResponse
    {
        /// <summary>Em R$: o que teria sido economizado no posto mais barato de cada combustível.</summary>
        public decimal ValorAMais { get; set; }

        public IReadOnlyList<PrecoNoPostoResponse> Postos { get; set; } = [];
    }

    public class PrecoNoPostoResponse
    {
        public int TipoCombustivelId { get; set; }
        public string TipoCombustivelNome { get; set; } = string.Empty;
        public int PostoId { get; set; }
        public string PostoNome { get; set; } = string.Empty;
        public decimal Litros { get; set; }
        public decimal Valor { get; set; }

        /// <summary>R$/litro, ponderado pelos litros.</summary>
        public decimal PrecoMedio { get; set; }

        /// <summary>Nulo quando o combustível só foi comprado neste posto: não há com o que comparar.</summary>
        public decimal? ValorAMais { get; set; }
    }
}
