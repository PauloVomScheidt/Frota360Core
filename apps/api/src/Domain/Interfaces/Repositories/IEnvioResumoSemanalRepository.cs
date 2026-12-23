using Frota360.Domain.Entities;

namespace Frota360.Domain.Interfaces.Repositories
{
    public interface IEnvioResumoSemanalRepository
    {
        /// <summary>Quem recebe o resumo na empresa e ainda não teve o desta semana reservado.</summary>
        Task<IReadOnlyList<Usuario>> ListarDestinatariosAsync(int empresaId, DateTime semana);

        /// <summary>Falso quando a semana já estava reservada para o usuário.</summary>
        Task<bool> ReservarAsync(int usuarioId, DateTime semana);
        Task LiberarAsync(int usuarioId, DateTime semana);
    }
}
