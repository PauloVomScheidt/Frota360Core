import type { ManutencaoResponse, TipoManutencaoResponse } from '../api/types'
import { paraInputDate } from './format'
import { vencimentoExigido } from './vencimento'

/** aaaa-mm-dd + meses, parando no último dia do mês: 31/08 + 6 = 28/02. */
export function somarMeses(data: string, meses: number): string {
  const [ano, mes, dia] = data.split('-').map(Number)
  if (!ano || !mes || !dia) return ''
  const ultimoDia = new Date(ano, mes + meses, 0).getDate()
  const alvo = new Date(ano, mes - 1 + meses, Math.min(dia, ultimoDia))
  return [alvo.getFullYear(), `${alvo.getMonth() + 1}`.padStart(2, '0'), `${alvo.getDate()}`.padStart(2, '0')].join('-')
}

/** A API exige prazo posterior à execução. */
export function diaSeguinte(data: string): string | undefined {
  const [ano, mes, dia] = data.split('-').map(Number)
  return ano && mes && dia ? paraInputDate(new Date(ano, mes - 1, dia + 1, 12).toISOString()) : undefined
}

/** Só o que o usuário mudou; o que está ausente acompanha a sugestão. */
export interface EscolhaDaProxima {
  agendar?: boolean
  quilometragemPrevista?: string
  dataPrevista?: string
}

/**
 * A próxima parte do que foi executado, e não do que estava previsto. Já vem marcada quando o tipo
 * tem intervalo, salvo se a mesma manutenção já estiver agendada para o veículo.
 */
export function resolverProxima(
  escolha: EscolhaDaProxima,
  concluida: { quilometragemRealizada: string; dataRealizacao: string },
  tipo: TipoManutencaoResponse,
  jaAgendada?: ManutencaoResponse,
) {
  const km = Number(concluida.quilometragemRealizada)
  const temIntervalo = Boolean(tipo.intervaloKm || tipo.intervaloMeses)
  const vencimento = {
    quilometragemPrevista:
      escolha.quilometragemPrevista ?? (tipo.intervaloKm && km > 0 ? String(km + tipo.intervaloKm) : ''),
    dataPrevista:
      escolha.dataPrevista ?? (tipo.intervaloMeses ? somarMeses(concluida.dataRealizacao, tipo.intervaloMeses) : ''),
  }

  return {
    jaAgendada,
    agendar: escolha.agendar ?? (temIntervalo && !jaAgendada),
    ...vencimento,
    exigido: vencimentoExigido(tipo, vencimento),
  }
}

export type ProximaResolvida = ReturnType<typeof resolverProxima>

/** "a cada 10.000 km ou 6 meses"; nulo quando o tipo não tem intervalo. */
export function descreverIntervalo(tipo: Pick<TipoManutencaoResponse, 'intervaloKm' | 'intervaloMeses'>): string | null {
  const partes = [
    tipo.intervaloKm ? `${tipo.intervaloKm.toLocaleString('pt-BR')} km` : null,
    tipo.intervaloMeses ? `${tipo.intervaloMeses} ${tipo.intervaloMeses === 1 ? 'mês' : 'meses'}` : null,
  ].filter(Boolean)
  return partes.length > 0 ? partes.join(' ou ') : null
}
