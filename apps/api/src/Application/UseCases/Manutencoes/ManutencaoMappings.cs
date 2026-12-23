using System.Globalization;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;

namespace Frota360.Application.UseCases.Manutencoes
{
    /// <summary>
    /// Mapeamento centralizado de <see cref="Manutencao"/> para <see cref="ManutencaoResponse"/>.
    /// É aqui que "atrasada" e "km restantes" nascem: comparando o previsto com a quilometragem
    /// atual do veículo no instante da leitura, em vez de manter um status envelhecido no banco.
    /// </summary>
    public static class ManutencaoMappings
    {
        public static ManutencaoResponse ToResponse(this Manutencao m)
        {
            var kmAtual = m.Veiculo?.Quilometragem ?? 0;
            var pendente = m.Status == StatusManutencao.Pendente;

            return new ManutencaoResponse
            {
                Id = m.Id,
                VeiculoId = m.VeiculoId,
                VeiculoNome = m.Veiculo?.NomeVeiculo ?? string.Empty,
                VeiculoPlaca = m.Veiculo?.Placa ?? string.Empty,
                TipoManutencaoId = m.TipoManutencaoId,
                TipoManutencaoNome = m.Tipo?.Nome ?? string.Empty,
                QuilometragemPrevista = m.QuilometragemPrevista,
                DataPrevista = m.DataPrevista,
                Status = m.Status.ToString(),
                Observacao = m.Observacao,
                QuilometragemAtualVeiculo = kmAtual,
                KmRestantes = pendente ? m.QuilometragemPrevista - kmAtual : null,
                DiasRestantes = pendente ? DiasAte(m.DataPrevista) : null,
                Atrasada = pendente && VenceuPor(m, kmAtual),
                QuilometragemRealizada = m.QuilometragemRealizada,
                DataRealizacao = m.DataRealizacao,
                Custo = m.Custo,
                DataInclusao = m.DataInclusao
            };
        }

        /// <summary>Nula quando a manutenção não está pendente.</summary>
        public static SituacaoPendente? Situacao(this ManutencaoResponse m) => m switch
        {
            { Status: not nameof(StatusManutencao.Pendente) } => null,
            { Atrasada: true } => SituacaoPendente.Atrasada,
            { KmRestantes: <= RegrasDeManutencao.FaixaAvisoKm } => SituacaoPendente.Vencendo,
            { DiasRestantes: <= RegrasDeManutencao.FaixaAvisoDias } => SituacaoPendente.Vencendo,
            _ => SituacaoPendente.EmDia
        };

        /// <summary>
        /// Pendentes na frente, por situação e, dentro dela, pelo que estiver mais perto de vencer.
        /// Km e dias são comparados como fração da própria faixa de aviso. Espelha
        /// <c>ordenarPorUrgencia</c> (<c>apps/web/src/lib/manutencao.ts</c>).
        /// </summary>
        public static IOrderedEnumerable<ManutencaoResponse> OrdenarPorUrgencia(this IEnumerable<ManutencaoResponse> manutencoes)
            => manutencoes
                .OrderBy(m => m.Situacao() is null)
                .ThenBy(m => m.Situacao())
                .ThenBy(FracaoDaFaixaDeAviso);

        public static ResumoManutencoesResponse Resumir(this IReadOnlyCollection<ManutencaoResponse> pendentes)
        {
            var atrasadas = pendentes.Where(m => m.Situacao() == SituacaoPendente.Atrasada).ToList();
            var vencendo = pendentes.Where(m => m.Situacao() == SituacaoPendente.Vencendo).ToList();

            return new ResumoManutencoesResponse
            {
                Atrasadas = atrasadas.Count,
                Vencendo = vencendo.Count,
                Urgentes = atrasadas.Concat(vencendo)
                    .OrdenarPorUrgencia()
                    .ThenBy(m => m.Id)
                    .Take(RegrasDeManutencao.LimiteUrgentes)
                    .ToList()
            };
        }

        /// <summary>"faltam 300 km", "vence em 12 dias"... Espelha <c>detalheDaManutencao</c> (<c>apps/web/src/lib/manutencao.ts</c>).</summary>
        public static string DescreverPrazo(this ManutencaoResponse m)
        {
            if (m.Atrasada)
                return m.KmRestantes switch
                {
                    < 0 => $"{Milhar(-m.KmRestantes.Value)} km em atraso",
                    0 => "chegou ao km previsto",
                    _ => $"prazo venceu em {m.DataPrevista?.ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture)}"
                };

            var peloPrazo = m.KmRestantes is null
                || (double?)m.DiasRestantes / RegrasDeManutencao.FaixaAvisoDias < (double)m.KmRestantes / RegrasDeManutencao.FaixaAvisoKm;

            if (!peloPrazo)
                return $"faltam {Milhar(m.KmRestantes!.Value)} km";
            return m.DiasRestantes == 1 ? "vence amanhã" : $"vence em {m.DiasRestantes} dias";
        }

        private static string Milhar(int valor) => valor.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.');

        private static double? FracaoDaFaixaDeAviso(ManutencaoResponse m)
        {
            var porKm = (double?)m.KmRestantes / RegrasDeManutencao.FaixaAvisoKm;
            var porData = (double?)m.DiasRestantes / RegrasDeManutencao.FaixaAvisoDias;

            return porKm is null || porData < porKm ? porData : porKm;
        }

        private static int? DiasAte(DateTime? data) => (data?.Date - DateTime.Now.Date)?.Days;

        /// <summary>Vence no que vier primeiro: quilometragem atingida ou data prevista alcançada.</summary>
        private static bool VenceuPor(Manutencao m, int kmAtual)
            => kmAtual >= m.QuilometragemPrevista
               || DiasAte(m.DataPrevista) <= 0;
    }
}
