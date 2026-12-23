namespace Frota360.Application.DTOs.Rota.Response
{
    public class CondutorNoMomentoResponse
    {
        /// <summary>Confirmado, Possivel ou SemRegistro.</summary>
        public string Situacao { get; set; } = string.Empty;

        /// <summary>Uma só quando confirmado; vazia sem registro.</summary>
        public IReadOnlyList<RotaResponse> Rotas { get; set; } = [];

        /// <summary>As rotas vizinhas do veículo, só quando nenhuma cobre o momento.</summary>
        public RotaResponse? Anterior { get; set; }
        public RotaResponse? Seguinte { get; set; }
    }
}
