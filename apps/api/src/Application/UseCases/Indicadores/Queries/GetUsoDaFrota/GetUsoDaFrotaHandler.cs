using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Indicador.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Conferencia;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Indicadores.Queries.GetUsoDaFrota
{
    public sealed class GetUsoDaFrotaHandler(IRotaRepository rotaRepository,
                                             IVeiculoRepository veiculoRepository,
                                             IEmpresaRepository empresaRepository,
                                             ICurrentUserService currentUser)
        : IQueryHandler<GetUsoDaFrotaQuery, UsoDaFrotaResponse>
    {
        public async Task<UsoDaFrotaResponse> HandleAsync(GetUsoDaFrotaQuery query, CancellationToken cancellationToken = default)
        {
            var empresaId = currentUser.EmpresaId;
            var hoje = DateTime.Now.Date;
            var mes = MesDoIndicador.De(query.Filtro, hoje);
            var empresa = await empresaRepository.GetByIdAsync(empresaId)
                ?? throw new InvalidOperationException("Empresa não encontrada.");

            var rotas = await rotaRepository.ListarPontosAsync(empresaId);
            var veiculos = await veiculoRepository.GetAllAsync(empresaId);
            var usos = UsoDaFrota.Medir(rotas, veiculos, mes, hoje);

            return new UsoDaFrotaResponse
            {
                Ano = mes.Inicio.Year,
                Mes = mes.Inicio.Month,
                Meta = empresa.Metas.UsoDaFrota,
                DiasComRota = usos.Sum(u => u.DiasComRota),
                DiasUteis = usos.Sum(u => u.DiasUteis),
                Percentual = UsoDaFrota.Percentual(usos),
                PercentualMesAnterior = UsoDaFrota.Percentual(UsoDaFrota.Medir(rotas, veiculos, mes.Anterior, hoje)),
                PontosAConferir = PontosAConferir.Reunir(PontosAConferir.RotaAberta(
                    rotas, new(usos.Select(u => u.Veiculo.Id).ToHashSet(), mes.Inicio, mes.Fim, hoje))),
                Veiculos =
                [
                    .. usos.OrderBy(u => u.Percentual).ThenBy(u => u.Veiculo.NomeVeiculo).ThenBy(u => u.Veiculo.Id)
                        .Select(u => new UsoDoVeiculoResponse
                        {
                            VeiculoId = u.Veiculo.Id,
                            VeiculoNome = u.Veiculo.NomeVeiculo,
                            VeiculoPlaca = u.Veiculo.Placa,
                            DiasComRota = u.DiasComRota,
                            DiasUteis = u.DiasUteis,
                            Percentual = u.Percentual
                        })
                ]
            };
        }
    }
}
