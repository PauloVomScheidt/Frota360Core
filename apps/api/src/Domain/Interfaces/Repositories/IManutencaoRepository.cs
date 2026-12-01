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
        /// </summary>
        Task<(IReadOnlyList<Manutencao> Itens, int Total)> ConsultarAsync(int empresaId, FiltroManutencao filtro);

        /// <summary>
        /// Todas as pendentes da empresa, com veículo e tipo carregados — sem paginação, porque o
        /// conjunto é limitado pela frota e o resumo precisa do odômetro de cada veículo para saber
        /// o que está atrasado.
        /// </summary>
        Task<IEnumerable<Manutencao>> ListarPendentesAsync(int empresaId);

        Task<Manutencao?> GetByIdAsync(int id, int empresaId);

        /// <summary>Já existe manutenção pendente do mesmo tipo para o veículo na mesma quilometragem.</summary>
        Task<bool> ExisteDuplicadaAsync(int empresaId, int veiculoId, int tipoManutencaoId, int quilometragemPrevista, int? ignorarId = null);

        /// <summary>Usado antes de excluir um tipo, que não pode sumir deixando manutenções órfãs.</summary>
        Task<bool> ExisteComTipoAsync(int empresaId, int tipoManutencaoId);

        Task<Manutencao> AddAsync(Manutencao manutencao);
        Task<Manutencao> UpdateAsync(Manutencao manutencao);
        Task DeleteAsync(Manutencao manutencao);
    }
}
