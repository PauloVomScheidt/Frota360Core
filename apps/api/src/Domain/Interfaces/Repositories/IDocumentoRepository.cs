using Frota360.Domain.Entities;
using Frota360.Domain.Enums;

namespace Frota360.Domain.Interfaces.Repositories
{
    public interface IDocumentoRepository
    {
        /// <summary>Todos os documentos da empresa, com veículo e motorista, do que vence antes para o que vence depois.</summary>
        Task<IReadOnlyList<Documento>> ListarAsync(int empresaId);

        Task<Documento?> GetByIdAsync(int id, int empresaId);

        Task<bool> ExisteComVeiculoAsync(int empresaId, int veiculoId);

        /// <summary>O veículo ou o motorista já tem um documento deste tipo.</summary>
        Task<bool> ExisteDoTipoAsync(int empresaId, TipoDocumento tipo, int? veiculoId, int? motoristaId);

        Task<DateTime?> GetValidadeDaCnhAsync(int empresaId, int motoristaId);

        Task<Documento> AddAsync(Documento documento);
        Task<Documento> UpdateAsync(Documento documento);
        Task DeleteAsync(Documento documento);
    }
}
