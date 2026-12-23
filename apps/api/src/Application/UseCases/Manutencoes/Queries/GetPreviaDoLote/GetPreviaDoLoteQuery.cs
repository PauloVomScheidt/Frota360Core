using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Manutencao.Response;

namespace Frota360.Application.UseCases.Manutencoes.Queries.GetPreviaDoLote
{
    public sealed record GetPreviaDoLoteQuery(int TipoManutencaoId) : IQuery<IReadOnlyList<PreviaDoLoteResponse>>;
}
