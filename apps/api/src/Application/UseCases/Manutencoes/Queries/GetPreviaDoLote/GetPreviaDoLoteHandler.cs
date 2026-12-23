using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Manutencoes.Queries.GetPreviaDoLote
{
    public sealed class GetPreviaDoLoteHandler(IManutencaoRepository repository,
                                               IVeiculoRepository veiculoRepository,
                                               ICurrentUserService currentUser)
        : IQueryHandler<GetPreviaDoLoteQuery, IReadOnlyList<PreviaDoLoteResponse>>
    {
        public async Task<IReadOnlyList<PreviaDoLoteResponse>> HandleAsync(
            GetPreviaDoLoteQuery query, CancellationToken cancellationToken = default)
        {
            var veiculos = await veiculoRepository.GetAllAsync(currentUser.EmpresaId);
            var ultimas = (await repository.ListarUltimasRealizadasAsync(currentUser.EmpresaId, query.TipoManutencaoId))
                .ToDictionary(m => m.VeiculoId);
            var pendentes = (await repository.ListarPendentesAsync(currentUser.EmpresaId))
                .Where(m => m.TipoManutencaoId == query.TipoManutencaoId)
                .Select(m => m.ToResponse())
                .OrdenarPorUrgencia()
                .ThenBy(m => m.Id)
                .ToLookup(m => m.VeiculoId);

            return
            [
                .. veiculos.Where(v => v.Ativo).OrderBy(v => v.Placa).Select(v => new PreviaDoLoteResponse
                {
                    VeiculoId = v.Id,
                    Ultima = ultimas.GetValueOrDefault(v.Id) is { QuilometragemRealizada: { } km, DataRealizacao: { } data }
                        ? new UltimaManutencaoResponse { QuilometragemRealizada = km, DataRealizacao = data }
                        : null,
                    Pendentes =
                    [
                        .. pendentes[v.Id].Select(m => new PendenteDoLoteResponse
                        {
                            Id = m.Id,
                            QuilometragemPrevista = m.QuilometragemPrevista,
                            DataPrevista = m.DataPrevista
                        })
                    ]
                })
            ];
        }
    }
}
