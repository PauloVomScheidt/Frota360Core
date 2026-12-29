using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Frota360.Infrastructure.Repositories
{
    public class ManutencaoRepository(Frota360DbContext context) : IManutencaoRepository
    {
        public async Task<(IReadOnlyList<Manutencao> Itens, int Total)> ConsultarAsync(
            int empresaId, FiltroManutencao filtro)
        {
            var (veiculoId, status, de, ate) = (filtro.VeiculoId, filtro.Status, filtro.De, filtro.Ate);

            var consulta = context.Manutencoes.AsNoTracking()
                .Include(m => m.Veiculo)
                .Include(m => m.Tipo)
                .Where(m => m.EmpresaId == empresaId);

            if (veiculoId is not null)
                consulta = consulta.Where(m => m.VeiculoId == veiculoId);
            else
                consulta = consulta.Where(m => m.Status != StatusManutencao.Pendente || m.Veiculo!.Ativo);

            if (status is not null)
                consulta = consulta.Where(m => m.Status == status);

            if (filtro.SemCusto)
                consulta = consulta.Where(m => m.Status == StatusManutencao.Realizada && m.Custo == null);

            // A data que importa depende do status: uma pendência é situada pelo prazo,
            // uma manutenção feita pela execução. As duas pernas do OR ficam explícitas
            // (em vez de um ternário) porque `Status` tem conversão para texto e a
            // comparação simples é a que o EF traduz sem surpresa.
            //
            // Consequência aceita: pendência agendada só por km, sem DataPrevista, não
            // aparece quando há filtro de período — ela não está em data nenhuma.
            if (de is not null)
            {
                var inicio = de.Value.Date;
                consulta = consulta.Where(m =>
                    (m.Status == StatusManutencao.Pendente && m.DataPrevista >= inicio)
                    || (m.Status != StatusManutencao.Pendente && m.DataRealizacao >= inicio));
            }

            // "Até" é inclusivo: quem escolhe 11/08 espera ver o que caiu às 23h daquele dia.
            if (ate is not null)
            {
                var fim = ate.Value.Date.AddDays(1);
                consulta = consulta.Where(m =>
                    (m.Status == StatusManutencao.Pendente && m.DataPrevista < fim)
                    || (m.Status != StatusManutencao.Pendente && m.DataRealizacao < fim));
            }

            // Status é persistido como texto, então OrderBy(Status) sairia em ordem
            // alfabética. O que a tela quer é o que ainda precisa de ação primeiro,
            // e dentro disso o que vence antes.
            var total = await consulta.CountAsync();

            // ⚠️ `ThenBy(Id)` fecha a ordenação. Sem ele, duas manutenções do mesmo status e da
            // mesma quilometragem prevista podem trocar de lugar entre consultas — e a página 2
            // repetiria uma linha que a 1 já mostrou.
            var itens = await consulta
                .OrderBy(m => m.Status == StatusManutencao.Pendente ? 0 : 1)
                .ThenBy(m => m.QuilometragemPrevista)
                .ThenBy(m => m.Id)
                .Skip((filtro.Pagina - 1) * filtro.TamanhoPagina)
                .Take(filtro.TamanhoPagina)
                .ToListAsync();

            return (itens, total);
        }

        public async Task<IEnumerable<Manutencao>> ListarPendentesAsync(int empresaId)
            => await context.Manutencoes.AsNoTracking()
                .Include(m => m.Veiculo)
                .Include(m => m.Tipo)
                .Where(m => m.EmpresaId == empresaId && m.Status == StatusManutencao.Pendente && m.Veiculo!.Ativo)
                .ToListAsync();

        public async Task<IReadOnlyList<Manutencao>> ListarParaIndicadorAsync(int empresaId, DateTime de)
            => await context.Manutencoes.AsNoTracking()
                .Include(m => m.Veiculo)
                .Include(m => m.Tipo)
                .Where(m => m.EmpresaId == empresaId
                         && (m.Status == StatusManutencao.Pendente
                             || (m.Status == StatusManutencao.Realizada && m.DataRealizacao >= de)))
                .ToListAsync();

        // Rastreado (sem AsNoTracking): serve tanto para leitura quanto para update/conclusão.
        public async Task<Manutencao?> GetByIdAsync(int id, int empresaId)
            => await context.Manutencoes
                .Include(m => m.Veiculo)
                .Include(m => m.Tipo)
                .FirstOrDefaultAsync(m => m.Id == id && m.EmpresaId == empresaId);

        public async Task<bool> ExisteDuplicadaAsync(int empresaId, int veiculoId, int tipoManutencaoId, int? quilometragemPrevista, int? ignorarId = null)
            => await context.Manutencoes.AsNoTracking()
                .AnyAsync(m => m.EmpresaId == empresaId
                            && m.VeiculoId == veiculoId
                            && m.TipoManutencaoId == tipoManutencaoId
                            && m.QuilometragemPrevista == quilometragemPrevista
                            && m.Status == StatusManutencao.Pendente
                            && (ignorarId == null || m.Id != ignorarId));

        public async Task<bool> ExisteComTipoAsync(int empresaId, int tipoManutencaoId)
            => await context.Manutencoes.AsNoTracking()
                .AnyAsync(m => m.EmpresaId == empresaId && m.TipoManutencaoId == tipoManutencaoId);

        public async Task<bool> ExisteComVeiculoAsync(int empresaId, int veiculoId)
            => await context.Manutencoes.AsNoTracking()
                .AnyAsync(m => m.EmpresaId == empresaId && m.VeiculoId == veiculoId);

        public async Task<Manutencao?> GetUltimaRealizadaAsync(int empresaId, int veiculoId, int tipoManutencaoId)
            => await context.Manutencoes.AsNoTracking()
                .Where(m => m.EmpresaId == empresaId
                         && m.VeiculoId == veiculoId
                         && m.TipoManutencaoId == tipoManutencaoId
                         && m.Status == StatusManutencao.Realizada
                         && m.QuilometragemRealizada != null)
                .OrderByDescending(m => m.QuilometragemRealizada)
                .ThenByDescending(m => m.DataRealizacao)
                .FirstOrDefaultAsync();

        public async Task<IReadOnlyList<Manutencao>> ListarUltimasRealizadasAsync(int empresaId, int tipoManutencaoId)
            => await context.Manutencoes.AsNoTracking()
                .Where(m => m.EmpresaId == empresaId
                         && m.TipoManutencaoId == tipoManutencaoId
                         && m.Status == StatusManutencao.Realizada
                         && m.QuilometragemRealizada != null)
                .GroupBy(m => m.VeiculoId)
                .Select(g => g.OrderByDescending(m => m.QuilometragemRealizada).ThenByDescending(m => m.DataRealizacao).First())
                .ToListAsync();

        public async Task<IReadOnlyList<Manutencao>> ListarPorIdsAsync(int empresaId, IReadOnlyCollection<int> ids)
            => await context.Manutencoes.Where(m => m.EmpresaId == empresaId && ids.Contains(m.Id)).ToListAsync();

        public async Task GravarLoteAsync(IReadOnlyCollection<Manutencao> novas)
        {
            context.Manutencoes.AddRange(novas);
            await context.SaveChangesAsync();
        }

        public async Task<IReadOnlyList<Manutencao>> ListarDosVeiculosAsync(int empresaId, IReadOnlyCollection<int> veiculoIds)
            => await context.Manutencoes.AsNoTracking()
                .Include(m => m.Veiculo)
                .Include(m => m.Tipo)
                .Where(m => m.EmpresaId == empresaId && veiculoIds.Contains(m.VeiculoId))
                .ToListAsync();

        public async Task GravarImportacaoAsync(IReadOnlyCollection<Veiculo> veiculos, IReadOnlyCollection<Manutencao> manutencoes)
        {
            context.Veiculos.AddRange(veiculos);
            context.Manutencoes.AddRange(manutencoes);
            await context.SaveChangesAsync();
        }

        public async Task<Manutencao> AddAsync(Manutencao manutencao)
        {
            context.Manutencoes.Add(manutencao);
            await context.SaveChangesAsync();
            return manutencao;
        }

        public async Task<Manutencao> UpdateAsync(Manutencao manutencao)
        {
            context.Manutencoes.Update(manutencao);
            await context.SaveChangesAsync();
            return manutencao;
        }

        public async Task<Manutencao> ConcluirEAgendarAsync(Manutencao concluida, Manutencao proxima)
        {
            context.Manutencoes.Update(concluida);
            context.Manutencoes.Add(proxima);
            await context.SaveChangesAsync();
            return concluida;
        }

        public async Task DeleteAsync(Manutencao manutencao)
        {
            context.Manutencoes.Remove(manutencao);
            await context.SaveChangesAsync();
        }
    }
}
