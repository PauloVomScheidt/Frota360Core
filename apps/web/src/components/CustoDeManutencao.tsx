import { useQuery } from '@tanstack/react-query'
import { custosApi } from '../api/custos'
import type { CustoPorMesResponse } from '../api/types'
import { escalaDeTresMarcas, mediaDosMesesFechados, nomeDoMes, preencherMeses, rotuloDoMes } from '../lib/custo'
import { formatMoeda, formatMoedaCompacta, formatMoedaInteira } from '../lib/format'
import { mesAteHoje, ultimosMeses } from '../lib/periodo'
import { Bloco, RankingDeCusto } from './Blocos'

const ALTURA_ESCALA = 150
const MAXIMO_RANKING = 5

function BarrasPorMes({ meses }: { meses: CustoPorMesResponse[] }) {
  const { teto } = escalaDeTresMarcas(Math.max(0, ...meses.map((m) => m.total)))
  const media = mediaDosMesesFechados(meses)

  return (
    <>
      <div className="relative">
        {media !== null && (
          <div
            className="absolute right-0 left-0 z-[1]"
            style={{ bottom: 32 + (media / teto) * ALTURA_ESCALA, borderTop: '2px dashed var(--color-text-2)' }}
          />
        )}
        <ul className="m-0 grid list-none grid-cols-6 gap-1 p-0 sm:gap-3">
          {meses.map((m, i) => {
            const atual = i === meses.length - 1
            const fundo = atual ? 'var(--color-selecao)' : 'var(--color-card)'
            return (
              <li
                key={`${m.ano}-${m.mes}`}
                aria-label={`${nomeDoMes(m)}: ${m.total > 0 ? formatMoeda(m.total) : 'sem registros'}`}
                className="flex flex-col items-center justify-end rounded-xl pt-2"
                style={{ background: fundo, height: ALTURA_ESCALA + 64 }}
              >
                <span
                  className="relative z-[2] mb-1 hidden px-1 text-[13px] font-semibold whitespace-nowrap sm:inline"
                  style={{ background: fundo }}
                >
                  {m.total > 0 ? formatMoedaCompacta(m.total).replace('R$', '').trim() : '—'}
                </span>
                <span
                  className="block rounded-lg"
                  style={{
                    width: 'min(50px, 76%)',
                    height: m.total > 0 ? Math.max(4, (m.total / teto) * ALTURA_ESCALA) : 0,
                    background: atual ? 'var(--grafico-1)' : 'var(--grafico-2)',
                  }}
                />
                <span className="flex h-8 items-center text-sm" style={{ fontWeight: atual ? 600 : 400 }}>
                  {rotuloDoMes(m.ano, m.mes).slice(0, 3)}
                </span>
              </li>
            )
          })}
        </ul>
      </div>
      {media !== null && (
        <p className="m-0 flex flex-wrap items-center gap-2" style={{ color: 'var(--color-text-2)' }}>
          <span className="w-6" style={{ borderTop: '2px dashed var(--color-text-2)' }} />
          <span>
            Média dos meses fechados: <strong style={{ color: 'var(--color-text)' }}>{formatMoedaCompacta(media)}</strong>
          </span>
        </p>
      )}
    </>
  )
}

/** Só para quem tem `pode.verCustos`: o motorista receberia 403. */
export function CustoDeManutencao() {
  const hoje = new Date()
  const mes = { origem: 'Manutencao' as const, ...mesAteHoje(hoje) }
  const semestre = ultimosMeses(6, hoje)
  const filtroSemestre = { origem: 'Manutencao' as const, ...semestre }

  const mesQuery = useQuery({ queryKey: ['custos', 'resumo', mes], queryFn: () => custosApi.resumo(mes) })
  const semestreQuery = useQuery({
    queryKey: ['custos', 'resumo', filtroSemestre],
    queryFn: () => custosApi.resumo(filtroSemestre),
  })

  const periodo = `${hoje.toLocaleDateString('pt-BR', { month: 'long' }).replace(/^./, (c) => c.toUpperCase())}, até dia ${hoje.getDate()}`
  const meses = semestreQuery.data ? preencherMeses(semestreQuery.data.porMes, semestre) : []
  const semCusto = meses.every((m) => m.total === 0)

  return (
    <Bloco titulo="Custo de manutenção">
      <div className="grid grid-cols-1 gap-1.5 xl:grid-cols-[minmax(0,1.5fr)_minmax(0,1fr)]">
        <div className="card flex flex-col gap-4 p-[18px]">
          <div>
            <div style={{ color: 'var(--color-text-2)' }}>{periodo}</div>
            <div className="text-[27px] leading-tight font-semibold" style={{ letterSpacing: '-0.02em' }}>
              {mesQuery.data ? formatMoedaInteira(mesQuery.data.total) : '—'}
            </div>
          </div>
          {semestreQuery.isSuccess && !semCusto ? (
            <BarrasPorMes meses={meses} />
          ) : (
            <p className="m-0" style={{ color: semestreQuery.isError ? 'var(--color-danger)' : 'var(--color-text-muted)' }}>
              {semestreQuery.isPending
                ? 'Carregando custos…'
                : semestreQuery.isError
                  ? 'Não foi possível carregar o custo por mês.'
                  : 'Nenhuma manutenção com custo nos últimos 6 meses.'}
            </p>
          )}
        </div>
        <RankingDeCusto
          titulo="Mais gastaram com manutenção"
          descricao={periodo}
          itens={(mesQuery.data?.porVeiculo ?? [])
            .filter((v) => v.total > 0)
            .slice(0, MAXIMO_RANKING)
            .map((v) => ({ id: v.veiculoId, nome: v.veiculoNome, placa: v.veiculoPlaca, valor: v.total }))}
          pending={mesQuery.isPending}
          erro={mesQuery.isError}
          textoVazio="Nenhuma manutenção com custo no mês."
        />
      </div>
    </Bloco>
  )
}
