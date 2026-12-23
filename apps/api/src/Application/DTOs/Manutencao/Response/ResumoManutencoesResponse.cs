namespace Frota360.Application.DTOs.Manutencao.Response
{
    public class ResumoManutencoesResponse
    {
        public int Atrasadas { get; set; }

        /// <summary>Pendentes ainda não vencidas dentro de <c>FaixaAvisoKm</c> ou de <c>FaixaAvisoDias</c> (<c>RegrasDeManutencao</c>).</summary>
        public int Vencendo { get; set; }

        /// <summary>Atrasadas primeiro, depois vencendo; dentro de cada grupo, a mais perto de vencer antes.</summary>
        public IEnumerable<ManutencaoResponse> Urgentes { get; set; } = [];
    }
}
