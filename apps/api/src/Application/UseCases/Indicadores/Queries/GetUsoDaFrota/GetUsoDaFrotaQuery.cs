using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Indicador.Request;
using Frota360.Application.DTOs.Indicador.Response;

namespace Frota360.Application.UseCases.Indicadores.Queries.GetUsoDaFrota
{
    public sealed record GetUsoDaFrotaQuery(ConsultarIndicadorRequest Filtro) : IQuery<UsoDaFrotaResponse>;
}
