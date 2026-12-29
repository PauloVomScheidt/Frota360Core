import type { UseQueryResult } from '@tanstack/react-query'
import type { PrecoDoCombustivelResponse, PrecoNoPosto, RendimentoNoPosto } from '../api/types'
import { Bloco } from '../components/Blocos'
import { PaginaDoIndicador } from '../components/Indicadores'
import { Paginacao, TableStates } from '../components/Table'
import { formatLitros, formatMoeda } from '../lib/format'
import { formatPercentual, formatPrecoDoLitro, PRECO_DO_COMBUSTIVEL } from '../lib/indicador'
import { usePaginacao } from '../lib/paginacao'

function PagoAMais({ valorAMais }: Pick<PrecoNoPosto, 'valorAMais'>) {
  if (valorAMais == null) return <span style={{ color: 'var(--color-text-muted)' }}>único posto no mês</span>
  if (valorAMais === 0) return <span className="tag tag-success">Mais barato</span>
  return formatMoeda(valorAMais)
}

function PostosDoMes({ query }: { query: UseQueryResult<PrecoDoCombustivelResponse> }) {
  const paginacao = usePaginacao(query.data?.postos ?? [])
  return (
    <>
      <Bloco titulo="Postos do mês">
        <div className="card card-rolavel">
          <table className="table">
            <thead>
              <tr>
                <th>Combustível</th>
                <th>Posto</th>
                <th>Litros</th>
                <th>Preço médio</th>
                <th>Pago a mais</th>
              </tr>
            </thead>
            <tbody>
              <TableStates
                colSpan={5}
                pending={query.isPending}
                error={query.error}
                textoErro="Não foi possível carregar o indicador."
                empty={query.isSuccess && query.data.postos.length === 0}
                textoVazio="Nenhum abastecimento neste mês."
              />
              {paginacao.itensDaPagina.map((p) => (
                <tr key={`${p.tipoCombustivelId}-${p.postoId}`}>
                  <td className="font-semibold">{p.tipoCombustivelNome}</td>
                  <td>{p.postoNome}</td>
                  <td>{formatLitros(p.litros)}</td>
                  <td>{formatPrecoDoLitro(p.precoMedio)}</td>
                  <td>
                    <PagoAMais valorAMais={p.valorAMais} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Bloco>
      <Paginacao {...paginacao} />
    </>
  )
}

function Rendimento({ situacao, diferenca }: Pick<RendimentoNoPosto, 'situacao' | 'diferenca'>) {
  const quanto = formatPercentual(Math.abs(diferenca ?? 0))
  if (situacao === 'RendeMais') return <span className="tag tag-success">Rende {quanto} mais</span>
  if (situacao === 'RendeMenos') return <span className="tag tag-warning">Rende {quanto} menos</span>
  return (
    <span style={{ color: 'var(--color-text-muted)' }}>
      {situacao === 'SemDiferenca' ? 'Sem diferença relevante' : 'Poucos registros'}
    </span>
  )
}

const NOTA_DO_RENDIMENTO =
  'Compara cada veículo com ele mesmo nos outros postos, nos seis meses até o escolhido. São precisos 10 abastecimentos medidos no posto e outros 10 dos mesmos veículos fora dele, e diferença menor que 5% não conta. Ficam de fora a troca de combustível, o abastecimento fora do padrão e o que não chega a meio tanque. Trajeto e carga também mudam o consumo: um posto na serra pode render menos por causa da subida.'

function RendimentoPorPosto({ query }: { query: UseQueryResult<PrecoDoCombustivelResponse> }) {
  const paginacao = usePaginacao(query.data?.rendimento ?? [])
  return (
    <>
      <Bloco titulo="Rendimento por posto" nota={NOTA_DO_RENDIMENTO}>
        <div className="card card-rolavel">
          <table className="table">
            <thead>
              <tr>
                <th>Combustível</th>
                <th>Posto</th>
                <th>Rendimento</th>
                <th>Abastecimentos medidos</th>
              </tr>
            </thead>
            <tbody>
              <TableStates
                colSpan={4}
                pending={query.isPending}
                error={query.error}
                textoErro="Não foi possível carregar o rendimento."
                empty={query.isSuccess && query.data.rendimento.length === 0}
                textoVazio="Nenhum abastecimento nos últimos seis meses."
              />
              {paginacao.itensDaPagina.map((r) => (
                <tr key={`${r.tipoCombustivelId}-${r.postoId}`}>
                  <td className="font-semibold">{r.tipoCombustivelNome}</td>
                  <td>{r.postoNome}</td>
                  <td>
                    <Rendimento situacao={r.situacao} diferenca={r.diferenca} />
                  </td>
                  <td>{r.abastecimentosMedidos}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Bloco>
      <Paginacao {...paginacao} />
    </>
  )
}

export function PrecoDoCombustivelPage() {
  return (
    <PaginaDoIndicador definicao={PRECO_DO_COMBUSTIVEL}>
      {(query) => (
        <>
          <PostosDoMes query={query} />
          <RendimentoPorPosto query={query} />
        </>
      )}
    </PaginaDoIndicador>
  )
}
