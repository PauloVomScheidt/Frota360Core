import { useEffect, useState, type ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router-dom'
import { custosApi } from '../api/custos'
import { mensagensDeErro } from '../api/errors'
import type { DossieDoVeiculoResponse } from '../api/types'
import { veiculosApi } from '../api/veiculos'
import { useSession } from '../auth/useSession'
import { AppLayout, ErrorList, PageHeader } from '../components/AppLayout'
import { FiltroPilulas } from '../components/Blocos'
import { formatConsumo, formatCustoPorKm } from '../lib/custo'
import { nomeDoDocumento } from '../lib/documento'
import { formatDate, formatKm, formatMoeda } from '../lib/format'

type Versao = 'terceiros' | 'interna'

const MESES = ['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez']

const TITULO_ORIGINAL = document.title

/** O navegador usa o título da página como nome do PDF. */
function useNomeDoArquivo(nome: string | undefined) {
  useEffect(() => {
    if (nome) document.title = nome
    return () => {
      document.title = TITULO_ORIGINAL
    }
  }, [nome])
}

function Secao({ titulo, children }: { titulo: string; children: ReactNode }) {
  return (
    <section className="dossie-secao">
      <h3>{titulo}</h3>
      {children}
    </section>
  )
}

function Dados({ itens }: { itens: [string, ReactNode][] }) {
  return (
    <dl className="dossie-dados">
      {itens.map(([rotulo, valor]) => (
        <div key={rotulo}>
          <dt>{rotulo}</dt>
          <dd>{valor}</dd>
        </div>
      ))}
    </dl>
  )
}

const previsao = (a: DossieDoVeiculoResponse['atrasadas'][number]) =>
  [a.quilometragemPrevista != null && formatKm(a.quilometragemPrevista), a.dataPrevista && formatDate(a.dataPrevista)]
    .filter(Boolean)
    .join(' ou ')

function Historico({ dossie, interna }: { dossie: DossieDoVeiculoResponse; interna: boolean }) {
  return (
    <>
      <Secao titulo="Evolução do odômetro">
        {dossie.odometro.length === 0 ? (
          <p>Nenhuma leitura registrada.</p>
        ) : (
          <>
            <p>A maior leitura registrada em cada mês.</p>
            <ul className="dossie-odometro">
              {dossie.odometro.map((o) => (
                <li key={`${o.ano}-${o.mes}`}>
                  <span>
                    {MESES[o.mes - 1]}/{o.ano}
                  </span>
                  <strong>{formatKm(o.quilometragem)}</strong>
                </li>
              ))}
            </ul>
          </>
        )}
      </Secao>

      <Secao titulo="Manutenções atrasadas">
        {dossie.atrasadas.length === 0 ? (
          <p>Nenhuma manutenção agendada está atrasada.</p>
        ) : (
          <div className="card-rolavel">
            <table className="table">
              <thead>
                <tr>
                  <th>Manutenção</th>
                  <th>Prevista para</th>
                  <th>Situação</th>
                </tr>
              </thead>
              <tbody>
                {dossie.atrasadas.map((a, i) => (
                  <tr key={i}>
                    <td>{a.tipo}</td>
                    <td>{previsao(a)}</td>
                    <td>{a.prazo}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Secao>

      <Secao titulo="Documentos do veículo">
        {dossie.documentos.length === 0 ? (
          <p>Nenhum documento cadastrado.</p>
        ) : (
          <div className="card-rolavel">
            <table className="table">
              <thead>
                <tr>
                  <th>Documento</th>
                  <th>Vencimento</th>
                  <th>Situação</th>
                </tr>
              </thead>
              <tbody>
                {dossie.documentos.map((d, i) => (
                  <tr key={i}>
                    <td>{nomeDoDocumento(d)}</td>
                    <td>{formatDate(d.dataVencimento)}</td>
                    <td>{d.vencido ? 'Vencido' : 'Em dia'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Secao>

      <Secao titulo={`Manutenções feitas (${dossie.manutencoes.length})`}>
        {dossie.manutencoes.length === 0 ? (
          <p>Nenhuma manutenção registrada.</p>
        ) : (
          <div className="card-rolavel">
            <table className="table">
              <thead>
                <tr>
                  <th>Data</th>
                  <th>Quilometragem</th>
                  <th>Manutenção</th>
                  {interna && <th>Custo</th>}
                  {interna && <th>Observação</th>}
                </tr>
              </thead>
              <tbody>
                {dossie.manutencoes.map((m, i) => (
                  <tr key={i}>
                    <td>{formatDate(m.data)}</td>
                    <td>{m.quilometragem == null ? '—' : formatKm(m.quilometragem)}</td>
                    <td>{m.tipo}</td>
                    {interna && <td>{m.custo == null ? 'Sem custo' : formatMoeda(m.custo)}</td>}
                    {interna && <td>{m.observacao || '—'}</td>}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Secao>
    </>
  )
}

function useCustosDoVeiculo(veiculoId: number, ligado: boolean) {
  const recorte = { veiculoId }
  const resumo = useQuery({
    queryKey: ['custos', 'resumo', recorte],
    queryFn: () => custosApi.resumo(recorte),
    enabled: ligado,
  })
  const conferencia = useQuery({
    queryKey: ['custos', 'conferencia', recorte],
    queryFn: () => custosApi.conferencia(recorte),
    staleTime: 0,
    enabled: ligado,
  })
  return { resumo, conferencia }
}

function CustosDoVeiculo({ resumo, conferencia }: ReturnType<typeof useCustosDoVeiculo>) {
  if (!resumo.data || !conferencia.data) return null
  const r = resumo.data
  return (
    <>
      <Secao titulo="Custos do período">
        <Dados
          itens={[
            ['Custo total', formatMoeda(r.total)],
            ['Combustível', formatMoeda(r.totalAbastecimento)],
            ['Manutenção', formatMoeda(r.totalManutencao)],
            ['Despesas', formatMoeda(r.totalDespesa)],
            ['Custo por km', formatCustoPorKm(r.custoPorKm)],
            ['Km em rotas encerradas', formatKm(r.kmTotal)],
            ['Consumo médio', formatConsumo(r.consumoMedio)],
          ]}
        />
      </Secao>
      <Secao titulo="Pontos para conferir">
        {conferencia.data.length === 0 ? (
          <p>Nada a conferir.</p>
        ) : (
          <ul>
            {conferencia.data.map((ponto) => (
              <li key={ponto.tipo}>{ponto.texto}</li>
            ))}
          </ul>
        )}
      </Secao>
    </>
  )
}

export function DossieDoVeiculoPage() {
  const id = Number(useParams().id)
  const user = useSession()
  const [versao, setVersao] = useState<Versao>('terceiros')
  const interna = versao === 'interna'

  const query = useQuery({
    queryKey: ['veiculos', 'dossie', id, versao],
    queryFn: () => veiculosApi.dossie(id, interna),
    // Manutenção, documento, rota e abastecimento mudam o documento, e nem todos invalidam os veículos.
    staleTime: 0,
  })
  const custos = useCustosDoVeiculo(id, interna)
  const dossie = query.data
  const erro = query.error ?? (interna ? (custos.resumo.error ?? custos.conferencia.error) : null)
  const montado = !erro && dossie && (!interna || (custos.resumo.isSuccess && custos.conferencia.isSuccess))
  const atualizando = query.isFetching || custos.resumo.isFetching || custos.conferencia.isFetching

  useNomeDoArquivo(dossie && `Dossiê ${dossie.placa}${interna ? ' (uso interno)' : ''}`)

  return (
    <AppLayout>
      <div className="nao-imprimir">
        <PageHeader
          titulo="Dossiê do veículo"
          subtitulo="O histórico em um documento, para revenda ou prestação de contas. Na janela de impressão, escolha “Salvar como PDF”."
          acoes={
            <>
              <Link to="/veiculos" className="btn btn-secondary">
                Todos os veículos
              </Link>
              <button type="button" className="btn btn-primary" disabled={!montado || atualizando} onClick={() => window.print()}>
                Imprimir ou salvar PDF
              </button>
            </>
          }
        />
      </div>

      <div className="nao-imprimir flex flex-wrap items-center gap-3">
        <FiltroPilulas<Versao>
          rotulo="Versão"
          valor={versao}
          onMudar={setVersao}
          opcoes={[
            { valor: 'terceiros', rotulo: 'Para terceiros' },
            { valor: 'interna', rotulo: 'Uso interno' },
          ]}
        />
        <span style={{ color: 'var(--color-text-muted)' }}>
          {interna
            ? 'Com custos, observações e pontos para conferir. Não entregue a compradores.'
            : 'Sem custos, observações nem pontos para conferir.'}
        </span>
      </div>

      {erro && <ErrorList mensagens={mensagensDeErro(erro, 'Não foi possível montar o dossiê.')} />}
      {!erro && !montado && <p role="status">Montando o dossiê…</p>}

      {montado && (
        <article className="dossie" aria-label={`Dossiê do veículo ${dossie.placa}`}>
          <header className="dossie-topo">
            <div>
              <h2>{dossie.nome}</h2>
              <div className="placa">{dossie.placa}</div>
            </div>
            <div className="dossie-emissao">
              <strong>{user?.nomeEmpresa}</strong>
              <div>Emitido em {formatDate(new Date().toISOString())}</div>
              {interna && <div className="tag tag-warning">Uso interno</div>}
            </div>
          </header>

          <Dados
            itens={[
              ['Marca', dossie.marca],
              ['Ano do modelo', dossie.ano ?? 'Não informado'],
              ['Categoria', dossie.categoria ?? 'Não informada'],
              ['Odômetro atual', formatKm(dossie.quilometragem)],
              [
                'Período dos registros',
                dossie.primeiroRegistro
                  ? `${formatDate(dossie.primeiroRegistro)} a ${formatDate(dossie.ultimoRegistro)}`
                  : 'Sem registros',
              ],
            ]}
          />

          {interna && <CustosDoVeiculo {...custos} />}
          <Historico dossie={dossie} interna={interna} />

          <footer className="dossie-rodape">
            Este documento reúne o que a empresa registrou no Frota360 no período indicado. Não é laudo nem vistoria, e
            serviços feitos fora do sistema não aparecem.
          </footer>
        </article>
      )}
    </AppLayout>
  )
}
