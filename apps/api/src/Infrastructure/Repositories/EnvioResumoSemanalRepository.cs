using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Frota360.Infrastructure.Repositories
{
    public class EnvioResumoSemanalRepository(Frota360DbContext context) : IEnvioResumoSemanalRepository
    {
        public async Task<IReadOnlyList<Usuario>> ListarDestinatariosAsync(int empresaId, DateTime semana)
            => await context.Usuarios.AsNoTracking()
                .Where(u => u.EmpresaId == empresaId
                         && u.Ativo
                         && u.RecebeResumoSemanal
                         && Roles.RecebemResumoSemanal.Contains(u.Role)
                         && !context.EnviosResumoSemanal.Any(e => e.UsuarioId == u.Id && e.Semana == semana))
                .OrderBy(u => u.Id)
                .ToListAsync();

        public async Task<bool> ReservarAsync(int usuarioId, DateTime semana)
        {
            // DateOnly: em SQL cru o EF mandaria o DateTime como timestamptz, que o Npgsql recusa.
            var dia = DateOnly.FromDateTime(semana);
            return await context.Database.ExecuteSqlAsync(
                $"""
                 INSERT INTO "EnvioResumoSemanal" ("UsuarioId", "Semana") VALUES ({usuarioId}, {dia})
                 ON CONFLICT ("UsuarioId", "Semana") DO NOTHING
                 """) == 1;
        }

        public async Task LiberarAsync(int usuarioId, DateTime semana)
            => await context.EnviosResumoSemanal
                .Where(e => e.UsuarioId == usuarioId && e.Semana == semana)
                .ExecuteDeleteAsync();
    }
}
