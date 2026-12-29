using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Indicador.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Indicadores.Queries.GetCustoPorKm
{
    public sealed class GetCustoPorKmHandler(ICustoRepository custoRepository,
                                             IVeiculoRepository veiculoRepository,
                                             IEmpresaRepository empresaRepository,
                                             ICurrentUserService currentUser)
        : IQueryHandler<GetCustoPorKmQuery, CustoPorKmResponse>
    {
        public async Task<CustoPorKmResponse> HandleAsync(GetCustoPorKmQuery query, CancellationToken cancellationToken = default)
        {
            var empresaId = currentUser.EmpresaId;
            var hoje = DateTime.Now.Date;
            var mes = MesDoIndicador.De(query.Filtro, hoje);
            var empresa = await empresaRepository.GetByIdAsync(empresaId)
                ?? throw new InvalidOperationException("Empresa não encontrada.");

            var meta = empresa.Metas.CustoPorKm;
            var veiculos = await veiculoRepository.GetAllAsync(empresaId);
            var medidas = await MedirAsync(empresaId, veiculos, mes);
            var anteriores = await MedirAsync(empresaId, veiculos, mes.Anterior);

            return new CustoPorKmResponse
            {
                Ano = mes.Inicio.Year,
                Mes = mes.Inicio.Month,
                Meta = meta,
                Acima = CustoPorKm.Acima(medidas, meta),
                AcimaMesAnterior = CustoPorKm.Acima(anteriores, meta),
                Comparados = medidas.Count(m => m.Diferenca is not null),
                SemCategoria = veiculos.Count(v => v.Ativo && v.CategoriaVeiculoId is null),
                Veiculos =
                [
                    .. medidas.OrderByDescending(m => m.Diferenca ?? decimal.MinValue).ThenBy(m => m.Veiculo.Id)
                        .Select(m => new CustoPorKmDoVeiculoResponse
                        {
                            VeiculoId = m.Veiculo.Id,
                            VeiculoNome = m.Veiculo.NomeVeiculo,
                            VeiculoPlaca = m.Veiculo.Placa,
                            CategoriaNome = m.Veiculo.Categoria?.Nome ?? string.Empty,
                            Custo = m.Custo,
                            Km = m.Km,
                            CustoPorKm = Math.Round(m.Valor, 2, MidpointRounding.AwayFromZero),
                            MediaDaCategoria = m.MediaDaCategoria is decimal media ? Math.Round(media, 2, MidpointRounding.AwayFromZero) : null,
                            Diferenca = m.Diferenca,
                            Acima = m.Diferenca > meta
                        })
                ]
            };
        }

        private async Task<IReadOnlyList<CustoPorKmDoVeiculo>> MedirAsync(int empresaId, IReadOnlyList<Veiculo> veiculos, MesDoIndicador mes)
        {
            var filtro = new FiltroCusto(De: mes.Inicio.AddMonths(1 - CustoPorKm.Meses), Ate: mes.Fim.AddDays(-1));

            return CustoPorKm.Medir(veiculos,
                await custoRepository.SomarPorVeiculoAsync(empresaId, filtro),
                await custoRepository.SomarKmPorVeiculoAsync(empresaId, filtro));
        }
    }
}
