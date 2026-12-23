import type { TipoManutencaoResponse, UltimaManutencao } from '../api/types'
import { formatDate, formatKm, paraInputDate } from './format'
import { somarMeses } from './proximaManutencao'

/**
 * Já feita, conta da última execução. Nunca feita, vale o próximo múltiplo do intervalo no odômetro:
 * somar ao km atual suporia que ela acabou de ser feita, e o veículo poderia rodar quase dois intervalos.
 */
export function preverManutencao(
  quilometragemAtual: number,
  tipo: Pick<TipoManutencaoResponse, 'intervaloKm' | 'intervaloMeses'>,
  ultima: UltimaManutencao | null,
  hoje: string,
) {
  const { intervaloKm, intervaloMeses } = tipo

  let km = ''
  if (intervaloKm) {
    const multiplo = Math.max(1, Math.ceil(quilometragemAtual / intervaloKm)) * intervaloKm
    km = String(ultima ? ultima.quilometragemRealizada + intervaloKm : multiplo)
  }

  let prazo = ''
  if (intervaloMeses) {
    prazo = somarMeses(ultima ? paraInputDate(ultima.dataRealizacao) : hoje, intervaloMeses)
    // A API recusa agendar no passado: prazo já vencido vira hoje.
    if (prazo < hoje) prazo = hoje
  }

  return { quilometragemPrevista: km, dataPrevista: prazo, origem: descreverOrigem(tipo, ultima) }
}

function descreverOrigem(
  { intervaloKm, intervaloMeses }: Pick<TipoManutencaoResponse, 'intervaloKm' | 'intervaloMeses'>,
  ultima: UltimaManutencao | null,
): string {
  if (!intervaloKm && !intervaloMeses) return ''
  if (ultima)
    return `Sugestão a partir da última, feita aos ${formatKm(ultima.quilometragemRealizada)} em ${formatDate(ultima.dataRealizacao)}.`

  const base = [
    intervaloKm && `próximo múltiplo de ${formatKm(intervaloKm)} no odômetro`,
    intervaloMeses && 'prazo contado de hoje',
  ].filter(Boolean)
  return `Sem registro desta manutenção neste veículo: ${base.join(' e ')}.`
}
