import type { ManutencaoResponse, TipoManutencaoResponse } from '../api/types'
import { formatDate, formatKm } from './format'

export interface VencimentoExigido {
  km: boolean
  prazo: boolean
  kmOpcional: boolean
  prazoOpcional: boolean
  explicacao: string
}

/** RN24: o intervalo cadastrado no tipo diz o que é obrigatório. Espelha `VencimentoDaManutencao.Exigir` da API. */
export function vencimentoExigido(
  tipo: Pick<TipoManutencaoResponse, 'intervaloKm' | 'intervaloMeses'> | undefined,
  preenchido: { quilometragemPrevista: string; dataPrevista: string },
): VencimentoExigido {
  const porKm = Boolean(tipo?.intervaloKm)
  const porTempo = Boolean(tipo?.intervaloMeses)
  const semIntervalo = !porKm && !porTempo

  return {
    km: porKm || (semIntervalo && !preenchido.dataPrevista),
    prazo: porTempo || (semIntervalo && !preenchido.quilometragemPrevista),
    kmOpcional: porTempo && !porKm,
    prazoOpcional: porKm && !porTempo,
    explicacao: explicar(porKm, porTempo),
  }
}

function explicar(porKm: boolean, porTempo: boolean): string {
  if (porKm && porTempo) return 'A manutenção vence no que vier primeiro: a quilometragem prevista ou o prazo.'
  if (porTempo) return 'Este tipo vence por tempo. Se informar também a quilometragem, vale o que vier primeiro.'
  if (porKm) return 'Este tipo vence por quilometragem. Se informar também um prazo, vale o que vier primeiro.'
  return 'Informe a quilometragem, o prazo ou os dois. Com os dois, vale o que vier primeiro.'
}

/** Campo vazio é "sem km": `Number('')` viraria 0. */
export function kmOuNulo(km: string | null | undefined): number | null {
  return km ? Number(km) : null
}

export function previstaPara(m: ManutencaoResponse): string {
  return m.quilometragemPrevista == null ? `até ${formatDate(m.dataPrevista)}` : `aos ${formatKm(m.quilometragemPrevista)}`
}
