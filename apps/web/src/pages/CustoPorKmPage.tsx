import type { UseQueryResult } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import type { CustoPorKmDoVeiculo, CustoPorKmResponse } from '../api/types'
import { Bloco, IdentidadeDoVeiculo } from '../components/Blocos'
import { PaginaDoIndicador } from '../components/Indicadores'
import { Paginacao, TableStates } from '../components/Table'
import { formatCustoPorKm } from '../lib/custo'
import { formatKm, formatMoeda } from '../lib/format'
import { CUSTO_POR_KM, formatPercentual } from '../lib/indicador'
import { usePaginacao } from '../lib/paginacao'

function Comparacao({ diferenca, acima }: Pick<CustoPorKmDoVeiculo, 'diferenca' | 'acima'>) {
  if (diferenca == null) return <span style={{ color: 'var(--color-text-muted)' }}>sem outro para comparar</span>
  if (diferenca === 0) return 'na média'
  const texto = `${formatPercentual(Math.abs(diferenca))} ${diferenca > 0 ? 'acima' : 'abaixo'} da média`
  return acima ? <span className="tag tag-warning">{texto}</span> : texto
}

function AvisoSemCategoria({ quantidade }: { quantidade: number }) {
  if (quantidade === 0) return null
  return (
    <div className="aviso">
      <strong>
        {quantidade === 1 ? '1 veículo sem categoria ficou' : `${quantidade} veículos sem categoria ficaram`} fora da
        comparação
      </strong>
      <div>
        A categoria é escolhida no cadastro do veículo. <Link to="/veiculos">Ver veículos</Link>
      </div>
    </div>
  )
}

function VeiculosComparados({ query }: { query: UseQueryResult<CustoPorKmResponse> }) {
  const paginacao = usePaginacao(query.data?.veiculos ?? [])
  return (
    <>
      <AvisoSemCategoria quantidade={query.data?.semCategoria ?? 0} />
      <Bloco titulo="Veículos comparados">
        <div className="card card-rolavel">
          <table className="table">
            <thead>
              <tr>
                <th>Veículo</th>
                <th>Categoria</th>
                <th>Custo e km</th>
                <th>Custo por km</th>
                <th>Média da categoria</th>
                <th>Comparação</th>
              </tr>
            </thead>
            <tbody>
              <TableStates
                colSpan={6}
                pending={query.isPending}
                error={query.error}
                textoErro="Não foi possível carregar o indicador."
                empty={query.isSuccess && query.data.veiculos.length === 0}
                textoVazio="Nenhum veículo com categoria, custo e km nos últimos três meses."
              />
              {paginacao.itensDaPagina.map((v) => (
                <tr key={v.veiculoId}>
                  <td>
                    <IdentidadeDoVeiculo nome={v.veiculoNome} placa={v.veiculoPlaca} />
                  </td>
                  <td>{v.categoriaNome}</td>
                  <td>
                    {formatMoeda(v.custo)} em {formatKm(v.km)}
                  </td>
                  <td className="font-semibold">{formatCustoPorKm(v.custoPorKm)}</td>
                  <td>{formatCustoPorKm(v.mediaDaCategoria)}</td>
                  <td>
                    <Comparacao diferenca={v.diferenca} acima={v.acima} />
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

export function CustoPorKmPage() {
  return <PaginaDoIndicador definicao={CUSTO_POR_KM}>{(query) => <VeiculosComparados query={query} />}</PaginaDoIndicador>
}
