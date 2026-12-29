using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Indicador.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Conferencia;
using Frota360.Application.UseCases.Rotas;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Indicadores.Queries.GetKmSemRota
{
    public sealed class GetKmSemRotaHandler(IRotaRepository rotaRepository,
                                            IVeiculoRepository veiculoRepository,
                                            IEmpresaRepository empresaRepository,
                                            ICurrentUserService currentUser)
        : IQueryHandler<GetKmSemRotaQuery, KmSemRotaResponse>
    {
        public async Task<KmSemRotaResponse> HandleAsync(GetKmSemRotaQuery query, CancellationToken cancellationToken = default)
        {
            var empresaId = currentUser.EmpresaId;
            var hoje = DateTime.Now.Date;
            var mes = MesDoIndicador.De(query.Filtro, hoje);
            var empresa = await empresaRepository.GetByIdAsync(empresaId)
                ?? throw new InvalidOperationException("Empresa não encontrada.");

            var rotas = await rotaRepository.ListarPontosAsync(empresaId);
            var veiculos = await veiculoRepository.GetAllAsync(empresaId);
            var intervalos = IntervalosSemRota.Calcular(rotas, veiculos).ToList();
            var medida = KmSemRota.Medir(rotas, intervalos, mes, hoje);

            return new KmSemRotaResponse
            {
                Ano = mes.Inicio.Year,
                Mes = mes.Inicio.Month,
                Meta = empresa.Metas.KmSemRota,
                Intervalos = medida.Intervalos,
                KmSemExplicacao = medida.KmSemExplicacao,
                KmTotal = medida.KmTotal,
                Percentual = medida.Percentual,
                PercentualMesAnterior = KmSemRota.Medir(rotas, intervalos, mes.Anterior, hoje).Percentual,
                PontosAConferir = PontosAConferir.Reunir(PontosAConferir.RotaAberta(
                    rotas, new(veiculos.Select(v => v.Id).ToHashSet(), mes.Inicio, mes.Fim, hoje)))
            };
        }
    }
}
