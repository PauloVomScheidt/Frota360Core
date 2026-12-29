using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Rota.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Rotas.Queries.GetIntervalosSemRota
{
    public sealed class GetIntervalosSemRotaHandler(IRotaRepository repository,
                                                    IVeiculoRepository veiculoRepository,
                                                    IAbastecimentoRepository abastecimentoRepository,
                                                    ICurrentUserService currentUser)
        : IQueryHandler<GetIntervalosSemRotaQuery, IReadOnlyList<IntervaloSemRotaResponse>>
    {
        public async Task<IReadOnlyList<IntervaloSemRotaResponse>> HandleAsync(
            GetIntervalosSemRotaQuery query, CancellationToken cancellationToken = default)
        {
            var empresaId = currentUser.EmpresaId;
            var intervalos = IntervalosSemRota.Calcular(
                await repository.ListarPontosAsync(empresaId), await veiculoRepository.GetAllAsync(empresaId)).ToList();

            if (intervalos.Count == 0)
                return [];

            var idsDasRotas = intervalos.SelectMany(i => new[] { i.Anterior.Id, i.Seguinte?.Id }).OfType<int>().Distinct().ToList();
            var rotas = (await repository.ListarPorIdsAsync(empresaId, idsDasRotas)).ToDictionary(r => r.Id, r => r.ToResponse());

            var idsDosVeiculos = intervalos.Select(i => i.Veiculo.Id).Distinct().ToList();
            var abastecimentos = (await abastecimentoRepository.ListarPontosAsync(empresaId, idsDosVeiculos)).ToLookup(a => a.VeiculoId);

            return
            [
                .. intervalos
                    .OrderByDescending(i => i.Seguinte?.DataInicio ?? DateTime.MaxValue)
                    .ThenByDescending(i => i.Km)
                    .Select(i => new IntervaloSemRotaResponse
                    {
                        VeiculoId = i.Veiculo.Id,
                        VeiculoPlaca = i.Veiculo.Placa,
                        VeiculoNome = i.Veiculo.NomeVeiculo,
                        KmDe = i.KmDe,
                        KmAte = i.KmAte,
                        Km = i.Km,
                        Anterior = rotas.GetValueOrDefault(i.Anterior.Id),
                        Seguinte = i.Seguinte is null ? null : rotas.GetValueOrDefault(i.Seguinte.Id),
                        Abastecimentos =
                        [
                            .. abastecimentos[i.Veiculo.Id]
                                .Where(a => a.Odometro > i.KmDe && a.Odometro <= i.KmAte)
                                .OrderBy(a => a.Odometro)
                                .Select(a => new LeituraNoIntervaloResponse { Data = a.Data, Odometro = a.Odometro })
                        ],
                        Explicacao = i.Explicacao
                    })
            ];
        }
    }
}
