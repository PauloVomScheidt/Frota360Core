using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Indicador.Request;
using Frota360.Application.DTOs.Indicador.Response;

namespace Frota360.Application.UseCases.Indicadores.Queries.GetKmSemRota
{
    public sealed record GetKmSemRotaQuery(ConsultarIndicadorRequest Filtro) : IQuery<KmSemRotaResponse>;
}
