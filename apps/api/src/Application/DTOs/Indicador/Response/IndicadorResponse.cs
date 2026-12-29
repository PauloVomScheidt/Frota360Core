using Frota360.Application.DTOs.Conferencia;

namespace Frota360.Application.DTOs.Indicador.Response
{
    public abstract class IndicadorResponse
    {
        public int Ano { get; set; }
        public int Mes { get; set; }

        /// <summary>Em %, definida pela empresa.</summary>
        public int Meta { get; set; }

        /// <summary>O que pode deixar o resultado incompleto (RN38).</summary>
        public IReadOnlyList<PontoAConferirResponse> PontosAConferir { get; set; } = [];
    }

    public abstract class IndicadorPercentualResponse : IndicadorResponse
    {
        /// <summary>Em %, com uma casa. Nulo quando não há o que medir: nunca é zero por falta de dado.</summary>
        public decimal? Percentual { get; set; }

        public decimal? PercentualMesAnterior { get; set; }
    }
}
