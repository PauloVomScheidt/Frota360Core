using Frota360.Domain.Enums;

namespace Frota360.Application.DTOs.Manutencao.Request
{
    /// <summary>Os filtros da lista mais a situação, que na tela é uma aba. A paginação é ignorada.</summary>
    public class ExportarManutencoesRequest : ConsultarManutencoesRequest
    {
        /// <summary>Só faz sentido para pendentes: preenchida, as concluídas ficam de fora.</summary>
        public SituacaoPendente? Situacao { get; set; }
    }
}
