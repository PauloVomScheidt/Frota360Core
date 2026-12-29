import type { UseQueryResult } from '@tanstack/react-query'
import type { UsoDaFrotaResponse } from '../api/types'
import { Bloco, IdentidadeDoVeiculo } from '../components/Blocos'
import { PaginaDoIndicador } from '../components/Indicadores'
import { Paginacao, TableStates } from '../components/Table'
import { formatPercentual, USO_DA_FROTA } from '../lib/indicador'
import { usePaginacao } from '../lib/paginacao'

function VeiculosDoMes({ query }: { query: UseQueryResult<UsoDaFrotaResponse> }) {
  const paginacao = usePaginacao(query.data?.veiculos ?? [])
  return (
    <>
      <Bloco titulo="Veículos, do menos usado ao mais usado">
        <div className="card card-rolavel">
          <table className="table">
            <thead>
              <tr>
                <th>Veículo</th>
                <th>Dias com rota</th>
                <th>Dias úteis</th>
                <th>Uso</th>
              </tr>
            </thead>
            <tbody>
              <TableStates
                colSpan={4}
                pending={query.isPending}
                error={query.error}
                textoErro="Não foi possível carregar o indicador."
                empty={query.isSuccess && query.data.veiculos.length === 0}
                textoVazio="Nenhum veículo para medir neste mês."
              />
              {paginacao.itensDaPagina.map((v) => (
                <tr key={v.veiculoId}>
                  <td>
                    <IdentidadeDoVeiculo nome={v.veiculoNome} placa={v.veiculoPlaca} />
                  </td>
                  <td>{v.diasComRota}</td>
                  <td>{v.diasUteis}</td>
                  <td>
                    <div className="barra min-w-[120px]" aria-hidden="true">
                      <span style={{ width: `${v.percentual ?? 0}%`, background: 'var(--color-accent)' }} />
                    </div>
                    <div className="mt-1.5 font-semibold">{formatPercentual(v.percentual)}</div>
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

export function UsoDaFrotaPage() {
  return <PaginaDoIndicador definicao={USO_DA_FROTA}>{(query) => <VeiculosDoMes query={query} />}</PaginaDoIndicador>
}
