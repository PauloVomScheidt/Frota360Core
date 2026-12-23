using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Manutencoes.Queries.GetUltimaManutencao
{
    public sealed class GetUltimaManutencaoHandler(IManutencaoRepository repository, ICurrentUserService currentUser)
        : IQueryHandler<GetUltimaManutencaoQuery, UltimaManutencaoResponse?>
    {
        public async Task<UltimaManutencaoResponse?> HandleAsync(
            GetUltimaManutencaoQuery query, CancellationToken cancellationToken = default)
        {
            var ultima = await repository.GetUltimaRealizadaAsync(
                currentUser.EmpresaId, query.VeiculoId, query.TipoManutencaoId);

            return ultima is { QuilometragemRealizada: { } km, DataRealizacao: { } data }
                ? new UltimaManutencaoResponse { QuilometragemRealizada = km, DataRealizacao = data }
                : null;
        }
    }
}
