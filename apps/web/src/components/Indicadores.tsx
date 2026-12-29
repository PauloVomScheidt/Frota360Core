import { Fragment, useId, type ReactNode } from 'react'
import type { UseQueryResult } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import type { IndicadorResponse } from '../api/types'
import { nomeDoMes } from '../lib/custo'
import { chaveDoMes, corDoIndicador, formatPercentual, mesAnterior, periodoDoIndicador, type DefinicaoDoIndicador, type Mes } from '../lib/indicador'
import { useIndicador, useMesDoIndicador } from '../lib/useIndicador'
import { AppLayout, PageHeader } from './AppLayout'
import { Bloco, ColunaDoResumo } from './Blocos'
import { PontosAConferir } from './PontosAConferir'

export function SeletorDeMes({ meses, mes, onMudar }: { meses: Mes[]; mes: Mes; onMudar: (chave: string) => void }) {
  return (
    <select
      aria-label="Mês"
      className="input"
      style={{ width: 'auto' }}
      value={chaveDoMes(mes)}
      onChange={(e) => onMudar(e.target.value)}
    >
      {meses.map((m) => (
        <option key={chaveDoMes(m)} value={chaveDoMes(m)}>
          {nomeDoMes(m)}
        </option>
      ))}
    </select>
  )
}

export function CartaoDoIndicador<T extends IndicadorResponse>({
  definicao,
  query,
  mes,
  para,
  textoDoLink = 'Ver detalhes',
}: {
  definicao: DefinicaoDoIndicador<T>
  query: UseQueryResult<T>
  mes: Mes
  para: string
  textoDoLink?: string
}) {
  const id = useId()
  const leitura = query.data && definicao.ler(query.data)
  const espera = query.error ? 'Não foi possível carregar.' : 'Carregando…'
  return (
    <div role="group" aria-labelledby={id} className="card cartao-indicador">
      <div id={id} className="resumo-rotulo">
        {leitura && leitura.alcancada !== null && (
          <span className="ponto" style={{ background: corDoIndicador(leitura.alcancada) }} />
        )}
        {definicao.titulo}
      </div>
      <div className="resumo-valor">{leitura?.valor ?? '—'}</div>
      <div className="resumo-detalhe">{leitura?.detalhe ?? espera}</div>
      <dl className="resumo-itens">
        <div>
          <dt>{definicao.rotuloDaMeta}</dt>
          <dd>{formatPercentual(query.data?.meta)}</dd>
        </div>
        <div>
          <dt>{nomeDoMes(mesAnterior(mes))}</dt>
          <dd>{leitura?.anterior ?? '—'}</dd>
        </div>
      </dl>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <Link to={para} className="btn btn-secondary btn-p" aria-label={`${textoDoLink}: ${definicao.titulo}`}>
          {textoDoLink}
        </Link>
        {query.data && (
          <PontosAConferir
            pontos={query.data.pontosAConferir}
            numero={definicao.titulo}
            recorte={periodoDoIndicador(definicao, mes)}
          />
        )}
      </div>
    </div>
  )
}

function descreverMeta(alcancada: boolean | null): string {
  if (alcancada === null) return 'definida pela empresa'
  return alcancada ? 'dentro da meta' : 'fora da meta'
}

export function PaginaDoIndicador<T extends IndicadorResponse>({
  definicao,
  children,
}: {
  definicao: DefinicaoDoIndicador<T>
  children: (query: UseQueryResult<T>) => ReactNode
}) {
  const { meses, mes, mudarMes } = useMesDoIndicador()
  const query = useIndicador(definicao, mes)
  const leitura = query.data && definicao.ler(query.data)
  return (
    <AppLayout>
      <PageHeader
        titulo={definicao.titulo}
        subtitulo="Com meta e comparação com o mês anterior."
        acoes={
          <>
            <Link to={`/indicadores?mes=${chaveDoMes(mes)}`} className="btn btn-secondary">
              Todos os indicadores
            </Link>
            <SeletorDeMes meses={meses} mes={mes} onMudar={mudarMes} />
          </>
        }
      />

      <Bloco
        titulo="Resultado do mês"
        nota={definicao.nota}
        acoes={
          query.data && (
            <span className="pr-2">
              <PontosAConferir
                pontos={query.data.pontosAConferir}
                numero={definicao.titulo}
                recorte={periodoDoIndicador(definicao, mes)}
              />
            </span>
          )
        }
      >
        <div className="card resumo">
          <div className="resumo-grade resumo-grade-estreita">
            <ColunaDoResumo
              rotulo="Resultado"
              cor={leitura && corDoIndicador(leitura.alcancada)}
              valor={leitura?.valor ?? '—'}
              detalhe={leitura?.detalhe}
            />
            <ColunaDoResumo
              rotulo={definicao.rotuloDaMeta}
              valor={formatPercentual(query.data?.meta)}
              detalhe={leitura && descreverMeta(leitura.alcancada)}
            />
            <ColunaDoResumo
              rotulo="Mês anterior"
              valor={leitura?.anterior ?? '—'}
              detalhe={nomeDoMes(mesAnterior(mes))}
            />
          </div>
        </div>
      </Bloco>

      <Fragment key={chaveDoMes(mes)}>{children(query)}</Fragment>
    </AppLayout>
  )
}
