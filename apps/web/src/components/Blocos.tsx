import { useId, type ReactNode } from 'react'
import type { ManutencaoResponse } from '../api/types'
import { formatMoeda, formatMoedaInteira } from '../lib/format'
import { detalheDaManutencao, progressoDaManutencao, situacaoDaPendente, type IntervaloDoTipo } from '../lib/manutencao'

/** Bloco cinza com título; os cards brancos vão dentro. */
export function Bloco({
  titulo,
  acoes,
  nota,
  children,
}: {
  titulo: string
  acoes?: ReactNode
  nota?: ReactNode
  children: ReactNode
}) {
  const id = useId()
  return (
    <section className="bloco" aria-labelledby={id}>
      <div className="bloco-cabecalho">
        <h2 id={id}>{titulo}</h2>
        {acoes}
      </div>
      {children}
      {nota && <p className="bloco-nota">{nota}</p>}
    </section>
  )
}

export function FiltroPilulas<T extends string>({
  rotulo,
  opcoes,
  valor,
  onMudar,
}: {
  rotulo: string
  opcoes: { valor: T; rotulo: string; quantidade?: number }[]
  valor: T
  onMudar: (valor: T) => void
}) {
  return (
    <div role="group" aria-label={rotulo} className="filtro-pilulas">
      {opcoes.map((o) => (
        <button key={o.valor} type="button" aria-pressed={o.valor === valor} onClick={() => onMudar(o.valor)}>
          {o.rotulo}
          {o.quantidade !== undefined && <span className="tabular-nums">{o.quantidade}</span>}
        </button>
      ))}
    </div>
  )
}

export interface ItemDoResumo {
  rotulo: string
  valor: ReactNode
  cor?: string
}

export function ColunaDoResumo({
  rotulo,
  cor,
  valor,
  unidade,
  title,
  detalhe,
  itens,
}: {
  rotulo: string
  /** Cor do ponto ao lado do rótulo. */
  cor?: string
  valor: ReactNode
  unidade?: string
  title?: string
  detalhe?: ReactNode
  itens?: ItemDoResumo[]
}) {
  const id = useId()
  return (
    <div role="group" aria-labelledby={id} className="resumo-coluna">
      <div id={id} className="resumo-rotulo">
        {cor && <span className="ponto" style={{ background: cor }} />}
        {rotulo}
      </div>
      <div className="resumo-valor" title={title}>
        {valor}
        {unidade && <small> {unidade}</small>}
      </div>
      {detalhe && <div className="resumo-detalhe">{detalhe}</div>}
      {itens && (
        <dl className="resumo-itens">
          {itens.map((item) => (
            <div key={item.rotulo}>
              <dt>{item.rotulo}</dt>
              <dd style={{ color: item.cor }}>{item.valor}</dd>
            </div>
          ))}
        </dl>
      )}
    </div>
  )
}

/** Nome em destaque e placa em monoespaçada, com um complemento opcional ao lado dela. */
export function IdentidadeDoVeiculo({ nome, placa, detalhe }: { nome: ReactNode; placa: string; detalhe?: string }) {
  return (
    <>
      <div className="font-semibold">{nome}</div>
      <div style={{ color: 'var(--color-text-muted)' }}>
        <span className="placa">{placa}</span>
        {detalhe && ` · ${detalhe}`}
      </div>
    </>
  )
}

const CORES_DA_SITUACAO = {
  atrasada: { barra: 'var(--color-danger-barra)', texto: 'var(--color-danger)' },
  vencendo: { barra: 'var(--color-warning-barra)', texto: 'var(--color-warning)' },
  emDia: { barra: 'var(--color-accent)', texto: 'var(--color-text-2)' },
}

export function QuantoFalta({ manutencao, intervalo }: { manutencao: ManutencaoResponse; intervalo?: IntervaloDoTipo }) {
  const cor = CORES_DA_SITUACAO[situacaoDaPendente(manutencao)]
  return (
    <div className="min-w-[150px]">
      <div className="barra barra-alta" aria-hidden="true">
        <span style={{ width: `${progressoDaManutencao(manutencao, intervalo)}%`, background: cor.barra }} />
      </div>
      <div className="mt-1.5 font-semibold" style={{ color: cor.texto }}>
        {detalheDaManutencao(manutencao)}
      </div>
    </div>
  )
}

/** Barra dividida em partes proporcionais. Quem usa mostra os valores em texto ao lado. */
export function BarraDeComposicao({
  partes,
  altura = 12,
}: {
  partes: { chave: string; cor: string; valor: number }[]
  altura?: number
}) {
  const visiveis = partes.filter((p) => p.valor > 0)
  if (visiveis.length === 0) {
    return <div className="w-full rounded-full" style={{ height: altura, background: 'var(--color-trilho)' }} />
  }
  return (
    <div className="flex w-full gap-[3px]" style={{ height: altura }} aria-hidden="true">
      {visiveis.map((p) => (
        <span key={p.chave} className="rounded-full" style={{ flex: `${p.valor} 1 0`, minWidth: 4, background: p.cor }} />
      ))}
    </div>
  )
}

export interface ItemDoRanking {
  id: number
  nome: string
  placa: string
  valor: number
  detalhe?: string
}

export function RankingDeCusto({
  titulo,
  descricao,
  itens,
  pending,
  erro,
  textoVazio,
}: {
  titulo: string
  descricao: string
  itens: ItemDoRanking[]
  pending: boolean
  erro: boolean
  textoVazio: string
}) {
  const id = useId()
  const maior = Math.max(0, ...itens.map((i) => i.valor))
  const estado = pending
    ? 'Carregando custos…'
    : erro
      ? 'Não foi possível carregar os custos.'
      : itens.length === 0
        ? textoVazio
        : null

  return (
    <section className="card p-[18px]" aria-labelledby={id}>
      <h3 id={id} className="m-0 text-base">
        {titulo}
      </h3>
      <p style={{ color: 'var(--color-text-muted)' }}>{descricao}</p>
      {estado && (
        <p className="m-0" style={{ color: erro ? 'var(--color-danger)' : 'var(--color-text-muted)' }}>
          {estado}
        </p>
      )}
      <ol className="m-0 list-none p-0">
        {itens.map((item) => (
          <li key={item.id} className="py-3" style={{ borderTop: '1px solid var(--color-linha)' }}>
            <div className="flex justify-between gap-3">
              <div className="min-w-0">
                <div className="font-semibold">{item.nome}</div>
                <div className="placa" style={{ color: 'var(--color-text-muted)' }}>
                  {item.placa}
                </div>
              </div>
              <div className="text-right whitespace-nowrap">
                <div className="font-semibold tabular-nums" title={formatMoeda(item.valor)}>
                  {formatMoedaInteira(item.valor)}
                </div>
                {item.detalhe && (
                  <div className="text-sm" style={{ color: 'var(--color-text-muted)' }}>
                    {item.detalhe}
                  </div>
                )}
              </div>
            </div>
            <div className="barra mt-2" aria-hidden="true">
              <span style={{ width: `${(item.valor / maior) * 100}%`, background: 'var(--color-accent)' }} />
            </div>
          </li>
        ))}
      </ol>
    </section>
  )
}
