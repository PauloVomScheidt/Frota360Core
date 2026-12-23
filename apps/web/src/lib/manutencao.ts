import type { ManutencaoResponse, RotaResponse } from '../api/types'
import { formatDate } from './format'

/**
 * Dentro desta faixa a manutenção já aparece como "vencendo" — a mesma janela que a
 * LandingPage encena. Espelha `RegrasDeManutencao.FaixaAvisoKm` da API, que usa o mesmo
 * corte para contar as "vencendo" do `/manutencao/resumo`: mexeu numa, mexa na outra.
 */
export const FAIXA_AVISO = 500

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
  return (
    !m.atrasada &&
    m.status === 'Pendente' &&
    m.kmRestantes != null &&
    m.kmRestantes <= FAIXA_AVISO
  )
}

/** `kmRestantes` vem negativo quando o veículo já passou do ponto, e null fora de "Pendente". */
export function textoKmRestantes(km: number | null | undefined): string | null {
  if (km == null) return null
  if (km < 0) return `${Math.abs(km).toLocaleString('pt-BR')} km em atraso`
  return `faltam ${km.toLocaleString('pt-BR')} km`
}

/** Vencida só pela data tem km sobrando: dizer "faltam 300 km" contradiria a própria linha. */
export function detalheDaManutencao(m: ManutencaoResponse): string {
  if (!m.atrasada) return textoKmRestantes(m.kmRestantes) ?? ''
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

/** Quanto do intervalo já foi rodado, em %. O piso de 3 evita a barra invisível. */
export function progressoDaManutencao(m: ManutencaoResponse, intervaloKm?: number | null): number {
  if (m.atrasada) return 100
  const restante = (m.kmRestantes ?? 0) / (intervaloKm || INTERVALO_PADRAO_KM)
  return Math.min(100, Math.max(3, (1 - restante) * 100))
}

/** O servidor ordena por km previsto, que não é urgência: um carro pode estar longe dos 20.000 e outro, a 10 km dos 90.000. */
export function ordenarPorUrgencia(manutencoes: ManutencaoResponse[]): ManutencaoResponse[] {
  return [...manutencoes].sort(
    (a, b) => Number(b.atrasada) - Number(a.atrasada) || (a.kmRestantes ?? 0) - (b.kmRestantes ?? 0),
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
