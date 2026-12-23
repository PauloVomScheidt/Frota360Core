import type { ManutencaoResponse, RotaResponse, TipoManutencaoResponse } from '../api/types'
import { formatDate, formatKm } from './format'

/**
 * Dentro desta faixa a manutenção já aparece como "vencendo" — a mesma janela que a
 * LandingPage encena. Espelha `RegrasDeManutencao.FaixaAvisoKm` da API, que usa o mesmo
 * corte para contar as "vencendo" do `/manutencao/resumo`: mexeu numa, mexa na outra.
 */
export const FAIXA_AVISO = 500

/** O mesmo aviso, pela data prevista. Espelha `RegrasDeManutencao.FaixaAvisoDias`. */
export const FAIXA_AVISO_DIAS = 15

export const DESCRICAO_DA_FAIXA = `${formatKm(FAIXA_AVISO)} ou ${FAIXA_AVISO_DIAS} dias`

/**
 * `atrasada` tem precedência sobre tudo: é o campo que a API recalcula a cada leitura
 * comparando o km previsto com a quilometragem atual do veículo (§7.3.3). A ordem dos
 * `if` é a regra — "vencendo" só existe para o que ainda não venceu.
 *
 * `Cancelada` não é produzida por nenhum endpoint hoje, mas o enum a prevê.
 *
 * Vive em `lib/` e não dentro da página, como `statusDaRota`: `/manutencoes` e
 * `/minhas-rotas` precisam nomear o mesmo estado do mesmo jeito.
 */
export function badgeDaManutencao(m: ManutencaoResponse): { rotulo: string; classe: string } {
  if (m.atrasada) return { rotulo: 'Atrasada', classe: 'tag tag-danger' }

  if (m.status === 'Pendente') {
    return estaVencendo(m)
      ? { rotulo: 'Vencendo', classe: 'tag tag-warning' }
      : { rotulo: 'Pendente', classe: 'tag tag-accent' }
  }

  if (m.status === 'Realizada') return { rotulo: 'Concluída', classe: 'tag tag-success' }
  return { rotulo: 'Cancelada', classe: 'tag tag-neutral' }
}

/**
 * Pendente, ainda não vencida, e dentro da faixa de aviso. Exposta à parte porque a
 * cor do texto de andamento e a borda do alerta de `/minhas-rotas` acompanham a tag.
 */
export function estaVencendo(m: ManutencaoResponse): boolean {
  return !m.atrasada && m.status === 'Pendente' && fracaoDaFaixaDeAviso(m) <= 1
}

const fracaoPorKm = (m: ManutencaoResponse) => (m.kmRestantes == null ? Infinity : m.kmRestantes / FAIXA_AVISO)
const fracaoPorData = (m: ManutencaoResponse) =>
  m.diasRestantes == null ? Infinity : m.diasRestantes / FAIXA_AVISO_DIAS

/** Km e dias na mesma escala, a da própria faixa: até 1 está dentro do aviso, e o menor vence primeiro. */
function fracaoDaFaixaDeAviso(m: ManutencaoResponse): number {
  return Math.min(fracaoPorKm(m), fracaoPorData(m))
}

/** `kmRestantes` vem negativo quando o veículo já passou do ponto, e null fora de "Pendente" ou sem km previsto. */
export function textoKmRestantes(km: number | null | undefined): string | null {
  if (km == null) return null
  if (km < 0) return `${Math.abs(km).toLocaleString('pt-BR')} km em atraso`
  return `faltam ${km.toLocaleString('pt-BR')} km`
}

function textoDiasRestantes(dias: number): string {
  return dias === 1 ? 'vence amanhã' : `vence em ${dias} dias`
}

/** Vencida ou vencendo só pela data tem km sobrando: dizer "faltam 8.000 km" contradiria a própria linha. */
export function detalheDaManutencao(m: ManutencaoResponse): string {
  if (!m.atrasada) {
    const peloPrazo =
      m.diasRestantes != null && (m.kmRestantes == null || (estaVencendo(m) && fracaoPorData(m) < fracaoPorKm(m)))
    return peloPrazo ? textoDiasRestantes(m.diasRestantes!) : (textoKmRestantes(m.kmRestantes) ?? '')
  }
  if (m.kmRestantes != null && m.kmRestantes < 0) return textoKmRestantes(m.kmRestantes) ?? ''
  if (m.kmRestantes === 0) return 'chegou ao km previsto'
  return m.dataPrevista ? `prazo venceu em ${formatDate(m.dataPrevista)}` : 'prazo vencido'
}

export type SituacaoPendente = 'atrasada' | 'vencendo' | 'emDia'

export function situacaoDaPendente(m: ManutencaoResponse): SituacaoPendente {
  if (m.atrasada) return 'atrasada'
  return estaVencendo(m) ? 'vencendo' : 'emDia'
}

const INTERVALO_PADRAO_KM = 10_000
const INTERVALO_PADRAO_MESES = 6
const DIAS_POR_MES = 30

export type IntervaloDoTipo = Pick<TipoManutencaoResponse, 'intervaloKm' | 'intervaloMeses'>

/** Quanto do intervalo já passou, em %, no que estiver mais adiantado: km ou prazo. O piso de 3 evita a barra invisível. */
export function progressoDaManutencao(m: ManutencaoResponse, intervalo?: IntervaloDoTipo): number {
  if (m.atrasada) return 100
  const porKm = m.kmRestantes == null ? Infinity : m.kmRestantes / (intervalo?.intervaloKm || INTERVALO_PADRAO_KM)
  const diasDoIntervalo = (intervalo?.intervaloMeses || INTERVALO_PADRAO_MESES) * DIAS_POR_MES
  const porData = m.diasRestantes == null ? Infinity : m.diasRestantes / diasDoIntervalo
  const restante = Math.min(porKm, porData)
  return Math.min(100, Math.max(3, (1 - restante) * 100))
}

const ORDEM_DA_SITUACAO: Record<SituacaoPendente, number> = { atrasada: 0, vencendo: 1, emDia: 2 }

/**
 * O servidor ordena por km previsto, que não é urgência: um carro pode estar longe dos 20.000 e outro, a 10 km dos 90.000.
 * Espelha `OrdenarPorUrgencia` da API (`ManutencaoMappings`).
 */
export function ordenarPorUrgencia(manutencoes: ManutencaoResponse[]): ManutencaoResponse[] {
  return [...manutencoes].sort(
    (a, b) =>
      ORDEM_DA_SITUACAO[situacaoDaPendente(a)] - ORDEM_DA_SITUACAO[situacaoDaPendente(b)] ||
      fracaoDaFaixaDeAviso(a) - fracaoDaFaixaDeAviso(b),
  )
}

/** Rotas em andamento cujo traçado é mais longo do que o km que falta para uma manutenção do veículo. */
export function vencemNoMeioDaRota(rotas: RotaResponse[], pendentes: ManutencaoResponse[]) {
  return rotas.flatMap((rota) => {
    if (!rota.dataCalculoRota) return []
    const manutencao = pendentes.find(
      (m) =>
        m.veiculoId === rota.codigoVeiculo &&
        !m.atrasada &&
        m.kmRestantes != null &&
        m.kmRestantes >= 0 &&
        m.kmRestantes < rota.distanciaMetros / 1000,
    )
    return manutencao ? [{ rota, manutencao }] : []
  })
}
