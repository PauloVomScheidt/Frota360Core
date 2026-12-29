import { useState } from 'react'
import type { UseQueryResult } from '@tanstack/react-query'
import type { ManutencaoMedida, ManutencaoNoPrazoResponse, SituacaoNoPrazo } from '../api/types'
import { Bloco, FiltroPilulas, IdentidadeDoVeiculo } from '../components/Blocos'
import { PaginaDoIndicador } from '../components/Indicadores'
import { Paginacao, TableStates } from '../components/Table'
import { descreverKmEData, MANUTENCAO_NO_PRAZO, SITUACAO_NO_PRAZO } from '../lib/indicador'
import { usePaginacao } from '../lib/paginacao'

type Filtro = 'Todas' | SituacaoNoPrazo

function TabelaDeManutencoes({ manutencoes, query }: { manutencoes: ManutencaoMedida[]; query: UseQueryResult<ManutencaoNoPrazoResponse> }) {
  return (
    <div className="card card-rolavel">
      <table className="table">
        <thead>
          <tr>
            <th>Veículo</th>
            <th>Manutenção</th>
            <th>Previsto até</th>
            <th>Feita com</th>
            <th>Situação</th>
          </tr>
        </thead>
        <tbody>
          <TableStates
            colSpan={5}
            pending={query.isPending}
            error={query.error}
            textoErro="Não foi possível carregar o indicador."
            empty={query.isSuccess && manutencoes.length === 0}
            textoVazio="Nenhuma manutenção nesta situação."
          />
          {manutencoes.map((m) => (
            <tr key={m.id}>
              <td>
                <IdentidadeDoVeiculo nome={m.veiculoNome} placa={m.veiculoPlaca} />
              </td>
              <td>{m.tipoManutencaoNome}</td>
              <td>{descreverKmEData(m.quilometragemPrevista, m.dataPrevista)}</td>
              <td>
                {m.situacao === 'Atrasada' ? (
                  <span style={{ color: 'var(--color-text-muted)' }}>
                    não feita no mês{m.quilometragem != null && `, veículo com ${descreverKmEData(m.quilometragem)}`}
                  </span>
                ) : (
                  descreverKmEData(m.quilometragem, m.dataRealizacao)
                )}
              </td>
              <td>
                <span className={SITUACAO_NO_PRAZO[m.situacao].classe}>
                  {SITUACAO_NO_PRAZO[m.situacao].rotulo}
                </span>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

function ManutencoesDaConta({ query }: { query: UseQueryResult<ManutencaoNoPrazoResponse> }) {
  const [filtro, setFiltro] = useState<Filtro>('Todas')
  const manutencoes = query.data?.manutencoes ?? []
  const contar = (situacao: SituacaoNoPrazo) => manutencoes.filter((m) => m.situacao === situacao).length
  const paginacao = usePaginacao(filtro === 'Todas' ? manutencoes : manutencoes.filter((m) => m.situacao === filtro))

  function mudarFiltro(valor: Filtro) {
    setFiltro(valor)
    paginacao.onMudar(1)
  }

  return (
    <>
      <Bloco
        titulo="Manutenções da conta"
        acoes={
          <FiltroPilulas<Filtro>
            rotulo="Situação"
            valor={filtro}
            onMudar={mudarFiltro}
            opcoes={[
              { valor: 'Todas', rotulo: 'Todas', quantidade: manutencoes.length },
              { valor: 'Atrasada', rotulo: 'Atrasadas', quantidade: contar('Atrasada') },
              { valor: 'ForaDoPrazo', rotulo: 'Fora do prazo', quantidade: contar('ForaDoPrazo') },
              { valor: 'NoPrazo', rotulo: 'No prazo', quantidade: contar('NoPrazo') },
            ]}
          />
        }
      >
        <TabelaDeManutencoes manutencoes={paginacao.itensDaPagina} query={query} />
      </Bloco>
      <Paginacao {...paginacao} />
    </>
  )
}

export function ManutencaoNoPrazoPage() {
  return (
    <PaginaDoIndicador definicao={MANUTENCAO_NO_PRAZO}>
      {(query) => <ManutencoesDaConta query={query} />}
    </PaginaDoIndicador>
  )
}
