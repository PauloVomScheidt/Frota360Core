import type { UseQueryResult } from '@tanstack/react-query'
import type { PrecoDoCombustivelResponse, PrecoNoPosto } from '../api/types'
import { Bloco } from '../components/Blocos'
import { PaginaDoIndicador } from '../components/Indicadores'
import { Paginacao, TableStates } from '../components/Table'
import { formatLitros, formatMoeda } from '../lib/format'
import { formatPrecoDoLitro, PRECO_DO_COMBUSTIVEL } from '../lib/indicador'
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

export function PrecoDoCombustivelPage() {
  return <PaginaDoIndicador definicao={PRECO_DO_COMBUSTIVEL}>{(query) => <PostosDoMes query={query} />}</PaginaDoIndicador>
}
