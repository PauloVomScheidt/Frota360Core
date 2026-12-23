import type { PreviaDoLote, TipoManutencaoResponse, VeiculoResponse } from '../api/types'
import { preverManutencao } from './previsaoDeManutencao'
import { resolverProxima } from './proximaManutencao'

export const LIMITE_DO_LOTE = 200

export type ModoDoLote = 'agendar' | 'feita'

/** RN28: espelha `RegrasDeLote.DividirNota` da API, que é quem grava. */
export function dividirNota(total: string, partes: number): number[] {
  if (!total || partes === 0) return []
  const centavos = Math.round(Number(total) * 100)
  const cota = Math.floor(centavos / partes)
  const sobra = centavos % partes
  return Array.from({ length: partes }, (_, i) => (cota + (i < sobra ? 1 : 0)) / 100)
}

/** Só o que o usuário mudou na linha; o que está ausente acompanha a sugestão. */
export interface EscolhaDaLinha {
  marcado?: boolean
  km?: string
  manterAgendada?: boolean
}

export interface LinhaDoLote {
  veiculo: VeiculoResponse
  ultima: PreviaDoLote['ultima']
  pendente: PreviaDoLote['pendentes'][number] | undefined
  marcado: boolean
  km: string
  conclui: boolean
  /** Nula quando não será agendada: não pedida, sem km ou com outra pendente do mesmo tipo. */
  proxima: { quilometragemPrevista: string; dataPrevista: string } | null
}

export function montarLinhas({
  modo,
  tipo,
  veiculos,
  previa,
  escolhas,
  dataRealizacao,
  agendarProxima,
  hoje,
}: {
  modo: ModoDoLote
  tipo: TipoManutencaoResponse
  veiculos: VeiculoResponse[]
  previa: PreviaDoLote[]
  escolhas: Record<number, EscolhaDaLinha>
  dataRealizacao: string
  agendarProxima: boolean
  hoje: string
}): LinhaDoLote[] {
  const veiculoPorId = new Map(veiculos.map((v) => [v.id, v]))

  return previa.flatMap(({ veiculoId, ultima, pendentes }) => {
    const veiculo = veiculoPorId.get(veiculoId)
    if (!veiculo) return []

    const escolha = escolhas[veiculoId] ?? {}
    const pendente = pendentes[0]
    const conclui = modo === 'feita' && Boolean(pendente) && !escolha.manterAgendada
    const km = escolha.km ?? sugerirKm(modo, tipo, veiculo, ultima, dataRealizacao, hoje)
    const sobraPendente = pendentes.length > (conclui ? 1 : 0)

    return {
      veiculo,
      ultima,
      pendente,
      marcado: escolha.marcado ?? false,
      km,
      conclui,
      proxima:
        modo === 'feita' && agendarProxima && km && !sobraPendente
          ? resolverProxima({}, { quilometragemRealizada: km, dataRealizacao }, tipo)
          : null,
    }
  })
}

/** Numa data passada o odômetro de hoje estaria errado, e a próxima sairia do km errado: quem lança informa. */
function sugerirKm(
  modo: ModoDoLote,
  tipo: TipoManutencaoResponse,
  veiculo: VeiculoResponse,
  ultima: PreviaDoLote['ultima'],
  dataRealizacao: string,
  hoje: string,
): string {
  if (modo === 'agendar') return preverManutencao(veiculo.quilometragem, tipo, ultima, hoje).quilometragemPrevista
  return dataRealizacao === hoje && veiculo.quilometragem > 0 ? String(veiculo.quilometragem) : ''
}

/** Quem já tem a mesma manutenção agendada fica fora do "todos" ao agendar: seria repetir o aviso. */
export function entraNoSelecionarTodos(modo: ModoDoLote, linha: LinhaDoLote): boolean {
  return modo === 'feita' || !linha.pendente
}
