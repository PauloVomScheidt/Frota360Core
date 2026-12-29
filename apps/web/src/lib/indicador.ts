import { indicadoresApi } from '../api/indicadores'
import type {
  CustoPorKmResponse,
  IndicadorPercentualResponse,
  IndicadorResponse,
  KmSemRotaResponse,
  ManutencaoNoPrazoResponse,
  PrecoDoCombustivelResponse,
  SituacaoNoPrazo,
  UsoDaFrotaResponse,
} from '../api/types'
import { formatDate, formatKm, formatMoeda } from './format'
import { paraIso } from './periodo'

export const SITUACAO_NO_PRAZO: Record<SituacaoNoPrazo, { rotulo: string; classe: string }> = {
  NoPrazo: { rotulo: 'No prazo', classe: 'tag tag-success' },
  ForaDoPrazo: { rotulo: 'Feita fora do prazo', classe: 'tag tag-warning' },
  Atrasada: { rotulo: 'Atrasada', classe: 'tag tag-danger' },
}

/** Uma casa, e "—" sem dado: zero afirmaria que nada foi feito no prazo. */
export function formatPercentual(valor: number | null | undefined): string {
  if (valor === null || valor === undefined) return '—'
  return `${valor.toLocaleString('pt-BR', { maximumFractionDigits: 1 })}%`
}

export interface Mes {
  ano: number
  mes: number
}

/** O mês corrente e os anteriores, do mais recente para o mais antigo. */
export function mesesRecentes(quantidade: number, hoje = new Date()): Mes[] {
  return Array.from({ length: quantidade }, (_, i) => {
    const data = new Date(hoje.getFullYear(), hoje.getMonth() - i, 1)
    return { ano: data.getFullYear(), mes: data.getMonth() + 1 }
  })
}

export function descreverKmEData(km?: number | null, data?: string | null): string {
  return [km != null && formatKm(km), data && formatDate(data)].filter(Boolean).join(' · ') || '—'
}

export const chaveDoMes = ({ ano, mes }: Mes) => `${ano}-${String(mes).padStart(2, '0')}`

export function mesAnterior({ ano, mes }: Mes): Mes {
  return mes === 1 ? { ano: ano - 1, mes: 12 } : { ano, mes: mes - 1 }
}

export interface LeituraDoIndicador {
  valor: string
  detalhe: string
  anterior: string
  /** Nulo quando não há o que medir. */
  alcancada: boolean | null
}

export interface DefinicaoDoIndicador<T extends IndicadorResponse> {
  chave: string
  titulo: string
  nota: string
  rotuloDaMeta: string
  buscar: (ano: number, mes: number) => Promise<T>
  ler: (dados: T) => LeituraDoIndicador
  /** Quantos meses o resultado cobre, contando o escolhido. */
  meses?: number
}

/** Os dias que o resultado cobre, para os links da conferência. */
export function periodoDoIndicador({ meses = 1 }: Pick<DefinicaoDoIndicador<IndicadorResponse>, 'meses'>, { ano, mes }: Mes) {
  return { de: paraIso(new Date(ano, mes - meses, 1)), ate: paraIso(new Date(ano, mes, 0)) }
}

const plural = (n: number, um: string, varios: string) => `${n.toLocaleString('pt-BR')} ${n === 1 ? um : varios}`

function lerPercentual(
  { percentual, percentualMesAnterior, meta }: IndicadorPercentualResponse,
  melhor: 'maior' | 'menor',
  detalhe: string,
  semDado: string,
): LeituraDoIndicador {
  const medido = percentual ?? null
  return {
    valor: formatPercentual(medido),
    detalhe: medido === null ? semDado : detalhe,
    anterior: formatPercentual(percentualMesAnterior),
    alcancada: medido === null ? null : melhor === 'maior' ? medido >= meta : medido <= meta,
  }
}

export const MANUTENCAO_NO_PRAZO: DefinicaoDoIndicador<ManutencaoNoPrazoResponse> = {
  chave: 'manutencao',
  titulo: 'Manutenção no prazo',
  nota: 'Feitas até o km e a data previstos, sobre todas as feitas no mês mais as atrasadas que continuam por fazer. Manutenção lançada sem previsão fica fora da conta.',
  rotuloDaMeta: 'Meta mínima',
  buscar: indicadoresApi.manutencaoNoPrazo,
  ler: (d) => lerPercentual(d, 'maior', `${d.noPrazo} de ${d.total} no prazo`, 'nenhuma manutenção para medir neste mês'),
}

export const KM_SEM_ROTA: DefinicaoDoIndicador<KmSemRotaResponse> = {
  chave: 'km-sem-rota',
  titulo: 'Km sem rota',
  nota: 'Km rodado fora de rota e ainda sem explicação, sobre todo o km do mês.',
  rotuloDaMeta: 'Meta máxima',
  buscar: indicadoresApi.kmSemRota,
  ler: (d) =>
    lerPercentual(
      d,
      'menor',
      d.intervalos === 0
        ? 'todo o km tem rota ou explicação'
        : `${formatKm(d.kmSemExplicacao)} sem explicação, em ${plural(d.intervalos, 'intervalo', 'intervalos')}`,
      'nenhum km rodado neste mês',
    ),
}

export const PRECO_DO_COMBUSTIVEL: DefinicaoDoIndicador<PrecoDoCombustivelResponse> = {
  chave: 'combustivel',
  titulo: 'Preço do combustível',
  nota: 'Quanto foi pago acima do posto mais barato que a empresa usou no mês, combustível por combustível. O mais barato pode ficar longe da rota: o número informa, não manda trocar. Combustível comprado em um posto só fica fora da conta.',
  rotuloDaMeta: 'Meta máxima',
  buscar: indicadoresApi.precoDoCombustivel,
  ler: (d) =>
    lerPercentual(
      d,
      'menor',
      `${formatMoeda(d.valorAMais)} acima do posto mais barato`,
      'nenhum combustível comprado em dois postos neste mês',
    ),
}

export const USO_DA_FROTA: DefinicaoDoIndicador<UsoDaFrotaResponse> = {
  chave: 'uso',
  titulo: 'Uso da frota',
  nota: 'Dias com rota sobre os dias de segunda a sexta, somando os veículos ativos. Feriado conta como dia útil, o mês corrente vai até ontem e rota ainda aberta conta só o dia da abertura.',
  rotuloDaMeta: 'Meta mínima',
  buscar: indicadoresApi.usoDaFrota,
  ler: (d) => lerPercentual(d, 'maior', `${plural(d.diasComRota, 'dia', 'dias')} com rota de ${plural(d.diasUteis, 'dia útil', 'dias úteis')}`, 'nenhum dia útil para medir ainda'),
}

export const CUSTO_POR_KM: DefinicaoDoIndicador<CustoPorKmResponse> = {
  chave: 'custo-por-km',
  titulo: 'Custo por km',
  nota: 'Custo por km de cada veículo nos últimos três meses, comparado à média da categoria dele. A comparação precisa de pelo menos dois veículos com custo e km na mesma categoria.',
  rotuloDaMeta: 'Limite acima da média',
  meses: 3,
  buscar: indicadoresApi.custoPorKm,
  ler: ({ acima, acimaMesAnterior, comparados }) => ({
    valor: acima == null ? '—' : String(acima),
    detalhe:
      acima == null
        ? 'nenhuma categoria com dois veículos para comparar'
        : `de ${plural(comparados, 'veículo passou', 'veículos passaram')} do limite da categoria`,
    anterior: acimaMesAnterior == null ? '—' : String(acimaMesAnterior),
    alcancada: acima == null ? null : acima === 0,
  }),
}

export function corDoIndicador(alcancada: boolean | null): string | undefined {
  if (alcancada === null) return undefined
  return alcancada ? 'var(--color-success-texto)' : 'var(--color-warning-barra)'
}

/** Três casas, como no visor da bomba. */
export function formatPrecoDoLitro(valor: number): string {
  return valor.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL', minimumFractionDigits: 3 })
}
