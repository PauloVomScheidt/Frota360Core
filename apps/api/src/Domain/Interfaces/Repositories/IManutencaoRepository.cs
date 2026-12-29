using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;

namespace Frota360.Domain.Interfaces.Repositories
{
    public interface IManutencaoRepository
    {
        /// <summary>
        /// Lista da empresa, com veículo e tipo carregados, filtrando opcionalmente por veículo,
        /// status e período.
        ///
        /// O período é aplicado sobre a <b>data relevante do status</b>: pendência é situada
        /// pela <c>DataPrevista</c>, manutenção feita pela <c>DataRealizacao</c>. <c>ate</c> é
        /// inclusivo (o repositório estende até o fim do dia).
        ///
        /// Pendência de veículo inativo só aparece quando o filtro pede aquele veículo; ela volta
        /// à fila se ele for reativado.
        /// </summary>
        Task<(IReadOnlyList<Manutencao> Itens, int Total)> ConsultarAsync(int empresaId, FiltroManutencao filtro);

        /// <summary>
        /// Todas as pendentes dos veículos ativos da empresa, com veículo e tipo carregados — sem paginação, porque o
        /// conjunto é limitado pela frota e o resumo precisa do odômetro de cada veículo para saber
        /// o que está atrasado.
        /// </summary>
        Task<IEnumerable<Manutencao>> ListarPendentesAsync(int empresaId);

        /// <summary>As pendentes e as realizadas a partir de <paramref name="de"/>, com veículo e tipo.</summary>
        Task<IReadOnlyList<Manutencao>> ListarParaIndicadorAsync(int empresaId, DateTime de);

        Task<Manutencao?> GetByIdAsync(int id, int empresaId);

        /// <summary>
        /// Já existe manutenção pendente do mesmo tipo para o veículo na mesma quilometragem. Com
        /// <paramref name="quilometragemPrevista"/> nula, procura outra pendente também sem km.
        /// </summary>
        Task<bool> ExisteDuplicadaAsync(int empresaId, int veiculoId, int tipoManutencaoId, int? quilometragemPrevista, int? ignorarId = null);

        /// <summary>Usado antes de excluir um tipo, que não pode sumir deixando manutenções órfãs.</summary>
        Task<bool> ExisteComTipoAsync(int empresaId, int tipoManutencaoId);

        Task<bool> ExisteComVeiculoAsync(int empresaId, int veiculoId);

        /// <summary>A execução de maior quilometragem daquele tipo no veículo; nula se nunca foi feita.</summary>
        Task<Manutencao?> GetUltimaRealizadaAsync(int empresaId, int veiculoId, int tipoManutencaoId);

        /// <summary>A última execução do tipo em cada veículo, pelo mesmo critério de <see cref="GetUltimaRealizadaAsync"/>.</summary>
        Task<IReadOnlyList<Manutencao>> ListarUltimasRealizadasAsync(int empresaId, int tipoManutencaoId);

        /// <summary>Rastreadas: o que mudar nelas é gravado por <see cref="GravarLoteAsync"/>.</summary>
        Task<IReadOnlyList<Manutencao>> ListarPorIdsAsync(int empresaId, IReadOnlyCollection<int> ids);

        /// <summary>
        /// Inclui as novas e grava, no mesmo SaveChanges, as alterações das manutenções e dos veículos
        /// carregados por <c>ListarPorIdsAsync</c>.
        /// </summary>
        Task GravarLoteAsync(IReadOnlyCollection<Manutencao> novas);

        /// <summary>Todas as manutenções, em qualquer situação, dos veículos pedidos, com veículo e tipo.</summary>
        Task<IReadOnlyList<Manutencao>> ListarDosVeiculosAsync(int empresaId, IReadOnlyCollection<int> veiculoIds);

        /// <summary>Veículos e manutenções novos, mais o odômetro já alterado nos veículos rastreados, num único SaveChanges.</summary>
        Task GravarImportacaoAsync(IReadOnlyCollection<Veiculo> veiculos, IReadOnlyCollection<Manutencao> manutencoes);

        Task<Manutencao> AddAsync(Manutencao manutencao);
        Task<Manutencao> UpdateAsync(Manutencao manutencao);

        /// <summary>Grava a conclusão e a próxima manutenção juntas: ou as duas entram, ou nenhuma.</summary>
        Task<Manutencao> ConcluirEAgendarAsync(Manutencao concluida, Manutencao proxima);

        Task DeleteAsync(Manutencao manutencao);
    }
}
