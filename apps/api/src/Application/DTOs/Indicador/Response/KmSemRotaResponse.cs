namespace Frota360.Application.DTOs.Indicador.Response
{
    public class KmSemRotaResponse : IndicadorPercentualResponse
    {
        /// <summary>Intervalos do mês ainda sem explicação.</summary>
        public int Intervalos { get; set; }

        public int KmSemExplicacao { get; set; }

        /// <summary>Km das rotas encerradas no mês mais todos os intervalos dele.</summary>
        public int KmTotal { get; set; }
    }
}
