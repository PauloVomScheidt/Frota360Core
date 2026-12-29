using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Conferencia;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Conferencia;
using Frota360.Application.UseCases.Rotas;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Custos.Queries.GetConferenciaDoCusto
{
    /// <summary>
    /// O que falta nos números de <c>/custo/resumo</c>, com o mesmo filtro. Fica fora dele porque o
    /// dashboard pede o resumo várias vezes e não mostra a conferência.
    /// </summary>
    public sealed class GetConferenciaDoCustoHandler(ICustoRepository custoRepository,
                                                     IVeiculoRepository veiculoRepository,
                                                     IRotaRepository rotaRepository,
                                                     IAbastecimentoRepository abastecimentoRepository,
                                                     ICurrentUserService currentUser)
        : IQueryHandler<GetConferenciaDoCustoQuery, IReadOnlyList<PontoAConferirResponse>>
    {
        public async Task<IReadOnlyList<PontoAConferirResponse>> HandleAsync(
            GetConferenciaDoCustoQuery query, CancellationToken cancellationToken = default)
        {
            var filtro = query.Data.ParaFiltro();

            // Nenhum destes sinais é de um motorista só: são do veículo.
            if (filtro.MotoristaId is not null)
                return [];

            var empresaId = currentUser.EmpresaId;
            var veiculos = (await veiculoRepository.GetAllAsync(empresaId))
                .Where(v => filtro.VeiculoId is null || v.Id == filtro.VeiculoId)
                .Where(v => filtro.CategoriaVeiculoId is null || v.CategoriaVeiculoId == filtro.CategoriaVeiculoId)
                .ToList();
            var recorte = new RecorteDaConferencia(
                veiculos.Select(v => v.Id).ToHashSet(), filtro.De?.Date, filtro.Ate?.Date.AddDays(1), DateTime.Now.Date);

            var semCusto = await custoRepository.ContarManutencoesSemCustoAsync(empresaId, filtro);
            var rotas = await rotaRepository.ListarPontosAsync(empresaId, filtro.VeiculoId);
            var abastecimentos = await abastecimentoRepository.ListarPontosAsync(empresaId, recorte.VeiculoIds);
            var consumos = await custoRepository.SomarConsumoPorVeiculoAsync(empresaId, filtro);

            // Com origem no filtro, a falta de abastecimento é do recorte, não do lançamento.
            var semAbastecimento = filtro.Origem is null
                ? PontosAConferir.VeiculoSemAbastecimento(
                    await custoRepository.SomarKmPorVeiculoAsync(empresaId, filtro),
                    await custoRepository.SomarPorVeiculoAsync(empresaId, filtro))
                : null;

            return PontosAConferir.Reunir(
                PontosAConferir.ManutencaoSemCusto(semCusto.Values.Sum()),
                semAbastecimento,
                PontosAConferir.RotaAberta(rotas, recorte),
                PontosAConferir.KmSemRota(IntervalosSemRota.Calcular(rotas, veiculos), recorte),
                PontosAConferir.AbastecimentoNaoConferido(abastecimentos, recorte),
                PontosAConferir.PoucosAbastecimentos(consumos));
        }
    }
}
