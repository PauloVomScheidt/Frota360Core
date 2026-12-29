namespace Frota360.Application.DTOs.Rota.Response
{
    /// <summary>Km que o veículo andou sem rota registrada (RN31).</summary>
    public class IntervaloSemRotaResponse
    {
        public int VeiculoId { get; set; }
        public string VeiculoPlaca { get; set; } = string.Empty;
        public string VeiculoNome { get; set; } = string.Empty;
        public int KmDe { get; set; }
        public int KmAte { get; set; }
        public int Km { get; set; }
        public RotaResponse? Anterior { get; set; }

        /// <summary>Nula no trecho depois da última rota, que só pode ser explicado quando a próxima abrir.</summary>
        public RotaResponse? Seguinte { get; set; }

        /// <summary>Leituras do odômetro dentro do intervalo, pistas de quando ele foi rodado.</summary>
        public IReadOnlyList<LeituraNoIntervaloResponse> Abastecimentos { get; set; } = [];

        /// <summary>Nula enquanto o intervalo está para conferir.</summary>
        public string? Explicacao { get; set; }
    }

    public class LeituraNoIntervaloResponse
    {
        public DateTime Data { get; set; }
        public int Odometro { get; set; }
    }
}
