import { useMemo } from 'react'
import { useQuery } from '@tanstack/react-query'
import { manutencoesApi } from '../api/manutencoes'
import { tiposManutencaoApi } from '../api/tiposManutencao'
import type { ManutencaoResponse } from '../api/types'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { ordenarPorUrgencia, situacaoDaPendente, type SituacaoPendente } from './manutencao'

/** O teto de `tamanhoPagina` da API. */
const LIMITE = 100

/**
 * As manutenções pendentes, da mais urgente para a menos. A API não filtra por "atrasada" nem
 * ordena por urgência, então isso é feito aqui, sobre uma página do tamanho máximo. Acima dela,
 * `urgentes` do resumo garante que as piores não fiquem de fora.
 */
export function useFilaDeManutencao(veiculoId?: number) {
  const gestao = pode.verDashboard(useSession()?.role)

  const filtro = { veiculoId, status: 'Pendente' as const, pagina: 1, tamanhoPagina: LIMITE }
  const pendentesQuery = useQuery({
    queryKey: ['manutencoes', filtro],
    queryFn: () => manutencoesApi.getAll(filtro),
  })
  // Resumo e tipos respondem 403 ao motorista.
  const resumoQuery = useQuery({
    queryKey: ['manutencoes', 'resumo'],
    queryFn: manutencoesApi.resumo,
    enabled: gestao,
  })
  const tiposQuery = useQuery({
    queryKey: ['tiposManutencao', 'ativos'],
    queryFn: () => tiposManutencaoApi.getAll(true),
    enabled: gestao,
  })

  const pagina = pendentesQuery.data
  const urgentes = resumoQuery.data?.urgentes

  const itens = useMemo(() => {
    if (!pagina) return []
    const porId = new Map(pagina.itens.map((m) => [m.id, m]))
    if (pagina.total > pagina.itens.length) {
      for (const m of urgentes ?? []) {
        if (veiculoId === undefined || m.veiculoId === veiculoId) porId.set(m.id, m)
      }
    }
    return ordenarPorUrgencia([...porId.values()])
  }, [pagina, urgentes, veiculoId])

  const intervaloPorTipo = useMemo(
    () => new Map((tiposQuery.data ?? []).map((t) => [t.id, t.intervaloKm])),
    [tiposQuery.data],
  )

  const total = pagina?.total ?? 0
  const contar = (situacao: SituacaoPendente) => itens.filter((m) => situacaoDaPendente(m) === situacao).length
  // Com filtro de veículo as contagens da frota inteira não servem; sem ele, são as do servidor.
  const resumo = veiculoId === undefined ? resumoQuery.data : undefined
  const atrasada = resumo?.atrasadas ?? contar('atrasada')
  const vencendo = resumo?.vencendo ?? contar('vencendo')

  return {
    pendentesQuery,
    resumoQuery,
    itens,
    total,
    incompleta: total > itens.length,
    contagens: { atrasada, vencendo, emDia: Math.max(0, total - atrasada - vencendo) },
    intervaloKm: (m: ManutencaoResponse) => intervaloPorTipo.get(m.tipoManutencaoId),
  }
}
