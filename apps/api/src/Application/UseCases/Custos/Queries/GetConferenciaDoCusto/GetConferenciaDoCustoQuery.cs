using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Conferencia;
using Frota360.Application.DTOs.Custo.Request;

namespace Frota360.Application.UseCases.Custos.Queries.GetConferenciaDoCusto
{
    public sealed record GetConferenciaDoCustoQuery(ResumoCustosRequest Data) : IQuery<IReadOnlyList<PontoAConferirResponse>>;
}
