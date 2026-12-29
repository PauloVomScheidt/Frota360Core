using Frota360.Application.DTOs.Conferencia;
using Frota360.Application.UseCases.Abastecimentos;
using Frota360.Application.UseCases.Rotas;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.ReadModels;

namespace Frota360.Application.UseCases.Conferencia
{
    /// <param name="Fim">Exclusivo.</param>
    public sealed record RecorteDaConferencia(IReadOnlySet<int> VeiculoIds, DateTime? De, DateTime? Fim, DateTime Hoje)
    {
        public bool Inclui(int veiculoId, DateTime data)
            => VeiculoIds.Contains(veiculoId) && !(data < De) && !(data >= Fim);
    }

    /// <summary>
    /// RN38: o que o sistema sabe que falta em cada número. Não vira nota nem percentual, e lista vazia
    /// não garante que o número esteja completo: gasto que ninguém lançou não deixa sinal.
    /// </summary>
    public static class PontosAConferir
    {
        private const int MaximoDePlacas = 5;

        public static IReadOnlyList<PontoAConferirResponse> Reunir(params PontoAConferirResponse?[] pontos)
            => [.. pontos.OfType<PontoAConferirResponse>()];

        public static PontoAConferirResponse? ManutencaoSemCusto(int quantidade)
            => Criar(TipoDePontoAConferir.ManutencaoSemCusto, quantidade,
                "1 manutenção concluída está sem custo. O custo real é maior.",
                $"{quantidade} manutenções concluídas estão sem custo. O custo real é maior.");

        public static PontoAConferirResponse? VeiculoSemAbastecimento(
            IEnumerable<KmPorVeiculo> kms, IEnumerable<TotalCustoPorVeiculo> custos)
        {
            var abastecidos = custos.Where(c => c.Origem == OrigemCusto.Abastecimento).Select(c => c.VeiculoId).ToHashSet();
            var placas = kms.Where(k => k.Km > 0 && !abastecidos.Contains(k.VeiculoId)).Select(k => k.VeiculoPlaca).ToList();

            return Criar(TipoDePontoAConferir.VeiculoSemAbastecimento, placas.Count,
                $"{Listar(placas)} rodou sem abastecimento lançado. O custo real é maior.",
                $"{Listar(placas)} rodaram sem abastecimento lançado. O custo real é maior.");
        }

        public static PontoAConferirResponse? RotaAberta(IEnumerable<PontoDeRota> rotas, RecorteDaConferencia recorte)
        {
            var quantidade = rotas.Count(r => r.Aberta && r.DataInicio < recorte.Hoje
                && recorte.VeiculoIds.Contains(r.VeiculoId) && !(r.DataInicio >= recorte.Fim));

            return Criar(TipoDePontoAConferir.RotaAberta, quantidade,
                "1 rota de outro dia continua aberta. O km e os dias dela ainda não entraram na conta.",
                $"{quantidade} rotas de outros dias continuam abertas. O km e os dias delas ainda não entraram na conta.");
        }

        public static PontoAConferirResponse? KmSemRota(IEnumerable<IntervaloSemRota> intervalos, RecorteDaConferencia recorte)
        {
            var doRecorte = intervalos
                .Where(i => i.Explicacao is null && recorte.Inclui(i.Veiculo.Id, i.Seguinte?.DataInicio ?? recorte.Hoje))
                .ToList();
            var km = doRecorte.Sum(i => i.Km).ToString("N0", Formato);

            return Criar(TipoDePontoAConferir.KmSemRota, doRecorte.Count,
                $"{km} km rodados sem rota não entram no km. O custo por km real é menor.");
        }

        public static PontoAConferirResponse? AbastecimentoNaoConferido(
            IReadOnlyCollection<PontoDeAbastecimento> abastecimentos, RecorteDaConferencia recorte)
        {
            var avisos = RegrasDeConsumo.Avaliar(abastecimentos);
            var quantidade = abastecimentos.Count(a => !a.Conferido && avisos.ContainsKey(a.Id) && recorte.Inclui(a.VeiculoId, a.Data));

            return Criar(TipoDePontoAConferir.AbastecimentoNaoConferido, quantidade,
                "1 abastecimento fora do padrão ainda não foi conferido. Litros ou odômetro errados mudam o resultado.",
                $"{quantidade} abastecimentos fora do padrão ainda não foram conferidos. Litros ou odômetro errados mudam o resultado.");
        }

        public static PontoAConferirResponse? PoucosAbastecimentos(IEnumerable<ConsumoPorVeiculo> consumos)
        {
            var placas = consumos.Where(c => c.Abastecimentos < 2).Select(c => c.VeiculoPlaca).ToList();

            return Criar(TipoDePontoAConferir.PoucosAbastecimentos, placas.Count,
                $"{Listar(placas)} tem um abastecimento só no período e fica fora do consumo médio.",
                $"{Listar(placas)} têm um abastecimento só no período e ficam fora do consumo médio.");
        }

        public static PontoAConferirResponse? ManutencaoSemPrevisao(IEnumerable<Manutencao> manutencoes, DateTime de, DateTime fim)
        {
            var quantidade = manutencoes.Count(m => m.Status == StatusManutencao.Realizada && m.DataRealizacao >= de && m.DataRealizacao < fim
                && m.QuilometragemPrevista is null && m.DataPrevista is null);

            return Criar(TipoDePontoAConferir.ManutencaoSemPrevisao, quantidade,
                "1 manutenção foi feita sem previsão e fica fora da conta.",
                $"{quantidade} manutenções foram feitas sem previsão e ficam fora da conta.");
        }

        public static PontoAConferirResponse? CombustivelEmUmPosto(IReadOnlyCollection<string> combustiveis)
            => Criar(TipoDePontoAConferir.CombustivelEmUmPosto, combustiveis.Count,
                $"{Listar(combustiveis)}: compra em um posto só, fora da comparação.",
                $"{Listar(combustiveis)}: compras em um posto só, fora da comparação.");

        public static PontoAConferirResponse? VeiculoSemCategoria(IEnumerable<Veiculo> veiculos)
        {
            var quantidade = veiculos.Count(v => v.Ativo && v.CategoriaVeiculoId is null);

            return Criar(TipoDePontoAConferir.VeiculoSemCategoria, quantidade,
                "1 veículo sem categoria fica fora da comparação.",
                $"{quantidade} veículos sem categoria ficam fora da comparação.");
        }

        private static PontoAConferirResponse? Criar(TipoDePontoAConferir tipo, int quantidade, string um, string? varios = null)
            => quantidade == 0 ? null : new() { Tipo = tipo.ToString(), Quantidade = quantidade, Texto = quantidade == 1 ? um : varios ?? um };

        private static string Listar(IReadOnlyCollection<string> nomes)
        {
            var visiveis = nomes.Order().Take(MaximoDePlacas).ToList();
            if (nomes.Count > MaximoDePlacas)
                return $"{string.Join(", ", visiveis)} e mais {nomes.Count - MaximoDePlacas}";

            return visiveis.Count > 1 ? $"{string.Join(", ", visiveis[..^1])} e {visiveis[^1]}" : string.Concat(visiveis);
        }

        private static readonly System.Globalization.CultureInfo Formato = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
    }
}
