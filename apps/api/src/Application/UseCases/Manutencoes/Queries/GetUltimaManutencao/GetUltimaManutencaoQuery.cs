using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Manutencao.Response;

namespace Frota360.Application.UseCases.Manutencoes.Queries.GetUltimaManutencao
{
    public sealed record GetUltimaManutencaoQuery(int VeiculoId, int TipoManutencaoId) : IQuery<UltimaManutencaoResponse?>;
}
