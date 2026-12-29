using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Rota.Response;

namespace Frota360.Application.UseCases.Rotas.Queries.GetIntervalosSemRota
{
    public sealed record GetIntervalosSemRotaQuery : IQuery<IReadOnlyList<IntervaloSemRotaResponse>>;
}
