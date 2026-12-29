using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Indicador.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Conferencia;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Indicadores.Queries.GetManutencaoNoPrazo
{
    public sealed class GetManutencaoNoPrazoHandler(IManutencaoRepository repository,
                                                    IVeiculoRepository veiculoRepository,
                                                    IEmpresaRepository empresaRepository,
                                                    ICurrentUserService currentUser)
        : IQueryHandler<GetManutencaoNoPrazoQuery, ManutencaoNoPrazoResponse>
    {
        public async Task<ManutencaoNoPrazoResponse> HandleAsync(
            GetManutencaoNoPrazoQuery query, CancellationToken cancellationToken = default)
        {
            var empresaId = currentUser.EmpresaId;
            var hoje = DateTime.Now.Date;
            var inicio = MesDoIndicador.De(query.Filtro, hoje).Inicio;
            var inicioAnterior = inicio.AddMonths(-1);

            var empresa = await empresaRepository.GetByIdAsync(empresaId)
                ?? throw new InvalidOperationException("Empresa não encontrada.");
            var manutencoes = await repository.ListarParaIndicadorAsync(empresaId, inicioAnterior);
            var veiculos = await veiculoRepository.GetAllAsync(empresaId);

            var medidas = await MedirAsync(empresaId, manutencoes, veiculos, inicio, hoje);
            var anteriores = await MedirAsync(empresaId, manutencoes, veiculos, inicioAnterior, hoje);

            return new ManutencaoNoPrazoResponse
            {
                Ano = inicio.Year,
                Mes = inicio.Month,
                Meta = empresa.Metas.ManutencaoNoPrazo,
                NoPrazo = medidas.Count(m => m.Situacao == SituacaoNoPrazo.NoPrazo),
                Total = medidas.Count,
                Percentual = ManutencaoNoPrazo.Percentual(medidas),
                PercentualMesAnterior = ManutencaoNoPrazo.Percentual(anteriores),
                PontosAConferir = PontosAConferir.Reunir(PontosAConferir.ManutencaoSemPrevisao(manutencoes, inicio, inicio.AddMonths(1))),
                Manutencoes =
                [
                    .. medidas
                        .OrderBy(m => m.Situacao)
                        .ThenByDescending(m => m.Situacao == SituacaoNoPrazo.Atrasada ? null : m.Manutencao.DataRealizacao)
                        .ThenBy(m => m.Manutencao.Id)
                        .Select(ToResponse)
                ]
            };
        }

        private async Task<IReadOnlyList<ManutencaoMedida>> MedirAsync(
            int empresaId, IReadOnlyList<Manutencao> manutencoes, IReadOnlyList<Veiculo> veiculos, DateTime inicio, DateTime hoje)
        {
            var fimDoMes = inicio.AddMonths(1).AddDays(-1);
            if (fimDoMes >= hoje)
                return ManutencaoNoPrazo.Medir(manutencoes, inicio, hoje, veiculos.ToDictionary(v => v.Id, v => v.Quilometragem));

            var odometros = await veiculoRepository.ListarOdometrosAteAsync(empresaId, fimDoMes);
            return ManutencaoNoPrazo.Medir(manutencoes, inicio, fimDoMes, odometros);
        }

        private static ManutencaoMedidaResponse ToResponse(ManutencaoMedida medida)
        {
            var m = medida.Manutencao;
            return new ManutencaoMedidaResponse
            {
                Id = m.Id,
                VeiculoId = m.VeiculoId,
                VeiculoNome = m.Veiculo?.NomeVeiculo ?? string.Empty,
                VeiculoPlaca = m.Veiculo?.Placa ?? string.Empty,
                TipoManutencaoNome = m.Tipo?.Nome ?? string.Empty,
                Situacao = medida.Situacao.ToString(),
                QuilometragemPrevista = m.QuilometragemPrevista,
                DataPrevista = m.DataPrevista,
                Quilometragem = medida.Quilometragem,
                DataRealizacao = medida.Situacao == SituacaoNoPrazo.Atrasada ? null : m.DataRealizacao
            };
        }
    }
}
