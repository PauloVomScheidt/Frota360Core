using Frota360.Application.UseCases.Veiculos;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Manutencoes
{
    public static class RegrasDeLote
    {
        public const int LimiteDeVeiculos = 200;

        public static async Task<TipoManutencao> ExigirTipoAsync(ITipoManutencaoRepository repository, int tipoId, int empresaId)
        {
            var tipo = await repository.GetByIdAsync(tipoId, empresaId)
                ?? throw new InvalidOperationException($"Tipo de manutenção {tipoId} não encontrado.");

            return tipo.Ativo
                ? tipo
                : throw new InvalidOperationException($"O tipo de manutenção \"{tipo.Nome}\" está inativo.");
        }

        public static async Task<Dictionary<int, Veiculo>> ExigirVeiculosAsync(
            IVeiculoRepository repository, IReadOnlyCollection<int> ids, int empresaId)
        {
            var veiculos = (await repository.ListarPorIdsAsync(empresaId, ids)).ToDictionary(v => v.Id);

            foreach (var id in ids)
            {
                if (!veiculos.TryGetValue(id, out var veiculo))
                    throw new InvalidOperationException($"Veículo {id} não encontrado.");

                RegrasDeVeiculo.ExigirAtivo(veiculo);
            }

            return veiculos;
        }

        /// <summary>A recusa de um item derruba o lote inteiro: a placa diz qual corrigir.</summary>
        public static void ExigirAgendavel(Veiculo veiculo, TipoManutencao tipo, int? quilometragemPrevista,
                                           DateTime? dataPrevista, IEnumerable<Manutencao> pendentes)
        {
            try
            {
                VencimentoDaManutencao.Exigir(tipo, quilometragemPrevista, dataPrevista);
            }
            catch (InvalidOperationException ex)
            {
                throw new InvalidOperationException($"{veiculo.Placa}: {ex.Message}");
            }

            if (pendentes.Any(p => p.VeiculoId == veiculo.Id
                                && p.TipoManutencaoId == tipo.Id
                                && p.QuilometragemPrevista == quilometragemPrevista))
                throw new InvalidOperationException(
                    $"{veiculo.Placa}: {VencimentoDaManutencao.MensagemDeDuplicada(tipo, quilometragemPrevista)}");
        }

        /// <summary>
        /// RN28: partes iguais, com os centavos que sobram distribuídos entre os primeiros, para a soma
        /// bater com a nota. Espelhada em <c>dividirNota</c> (<c>apps/web/src/lib/loteDeManutencao.ts</c>).
        /// </summary>
        public static decimal?[] DividirNota(decimal? valorTotal, int partes)
        {
            if (valorTotal is not decimal total)
                return new decimal?[partes];

            var centavos = (long)Math.Round(total * 100, MidpointRounding.AwayFromZero);
            var (cota, sobra) = Math.DivRem(centavos, partes);

            return [.. Enumerable.Range(0, partes).Select(i => (decimal?)(cota + (i < sobra ? 1 : 0)) / 100)];
        }
    }
}
