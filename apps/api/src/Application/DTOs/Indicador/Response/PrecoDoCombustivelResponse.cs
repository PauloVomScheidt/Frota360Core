namespace Frota360.Application.DTOs.Indicador.Response
{
    public class PrecoDoCombustivelResponse : IndicadorPercentualResponse
    {
        /// <summary>Em R$: o que teria sido economizado no posto mais barato de cada combustível.</summary>
        public decimal ValorAMais { get; set; }

        public IReadOnlyList<PrecoNoPostoResponse> Postos { get; set; } = [];

        /// <summary>RN40, nos seis meses até o escolhido: todo posto usado no período, medido ou não.</summary>
        public IReadOnlyList<RendimentoNoPostoResponse> Rendimento { get; set; } = [];
    }

    public class RendimentoNoPostoResponse
    {
        public int TipoCombustivelId { get; set; }
        public string TipoCombustivelNome { get; set; } = string.Empty;
        public int PostoId { get; set; }
        public string PostoNome { get; set; } = string.Empty;

        /// <summary>Quantos abastecimentos do posto entraram na conta.</summary>
        public int AbastecimentosMedidos { get; set; }

        /// <summary>Em %: positivo rende mais. Nulo com poucos registros.</summary>
        public decimal? Diferenca { get; set; }

        /// <summary>Um nome de <c>SituacaoDoRendimento</c>.</summary>
        public string Situacao { get; set; } = string.Empty;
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
