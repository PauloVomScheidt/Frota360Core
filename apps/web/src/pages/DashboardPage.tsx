import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { custosApi } from '../api/custos'
import { documentosApi } from '../api/documentos'
import { rotasApi } from '../api/rotas'
import { veiculosApi } from '../api/veiculos'
import type { ManutencaoResponse, ResumoDocumentos, RotaResponse, VeiculoResponse } from '../api/types'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { AppLayout, PageHeader } from '../components/AppLayout'
import {
  BarraDeComposicao,
  Bloco,
  ColunaDoResumo,
  FiltroPilulas,
  IdentidadeDoVeiculo,
  QuantoFalta,
  RankingDeCusto,
} from '../components/Blocos'
import { PainelCustoMensal } from '../components/PainelCustoMensal'
import { TableStates } from '../components/Table'
import type { AcaoDeNavegacao } from '../lib/acaoDeNavegacao'
import {
  corDaVariacao,
  formatConsumo,
  formatCustoPorKm,
  formatVariacao,
  preencherMeses,
  variacaoPercentual,
} from '../lib/custo'
import { donoDoDocumento, nomeDoDocumento, prazoDoDocumento, SITUACAO_DO_DOCUMENTO } from '../lib/documento'
import { useFilaDeManutencao } from '../lib/filaDeManutencao'
import { formatDate, formatDistancia, formatDuracao, formatKm, formatMoeda, formatMoedaInteira } from '../lib/format'
import { previstaPara } from '../lib/vencimento'
import { DESCRICAO_DA_FAIXA, situacaoDaPendente, vencemNoMeioDaRota, type SituacaoPendente } from '../lib/manutencao'
import { mesAteHoje, mesmoPeriodoDoMesPassado, rotuloDoTrecho, ultimosMeses } from '../lib/periodo'
import { DIAS_ALERTA_ROTA_ABERTA, diasEmAberto } from '../lib/rota'

const mutedText = 'var(--color-text-muted)'

const MAXIMO_LINHAS = 5

type FiltroDaFila = 'todas' | SituacaoPendente

function nomeDoMesCorrente(data: Date): string {
  const nome = data.toLocaleDateString('pt-BR', { month: 'long', year: 'numeric' })
  return nome.charAt(0).toUpperCase() + nome.slice(1)
}

function AcaoDaPendente({ manutencao }: { manutencao: ManutencaoResponse }) {
  const urgente = situacaoDaPendente(manutencao) !== 'emDia'
  const acao: AcaoDeNavegacao = { tipo: urgente ? 'concluir' : 'replanejar', manutencao }
  const rotulo = urgente ? 'Concluir' : 'Replanejar'
  return (
    <Link
      to="/manutencoes"
      state={{ acao }}
      className={urgente ? 'btn btn-primary btn-p' : 'btn btn-secondary btn-p'}
      aria-label={`${rotulo} ${manutencao.tipoManutencaoNome} do veículo ${manutencao.veiculoPlaca}`}
    >
      {rotulo}
    </Link>
  )
}

function AvisoNoMeioDaRota({ rotas, pendentes }: { rotas: RotaResponse[]; pendentes: ManutencaoResponse[] }) {
  const casos = vencemNoMeioDaRota(rotas, pendentes)
  if (casos.length === 0) return null

  return (
    <div className="aviso">
      <strong>Vai vencer no meio da rota</strong>
      {casos.map(({ rota, manutencao }) => (
        <div key={rota.id}>
          O {manutencao.veiculoPlaca} saiu para {rota.enderecoChegada}, trajeto de {formatDistancia(rota.distanciaMetros)},
          e faltam só {formatKm(manutencao.kmRestantes ?? 0)} para {manutencao.tipoManutencaoNome.toLowerCase()}.
        </div>
      ))}
    </div>
  )
}

function ManutencaoDaFrota({
  fila,
  rotas,
  veiculos,
  podeEditar,
}: {
  fila: ReturnType<typeof useFilaDeManutencao>
  rotas: RotaResponse[]
  veiculos: VeiculoResponse[]
  podeEditar: boolean
}) {
  const [filtro, setFiltro] = useState<FiltroDaFila>('todas')
  const { pendentesQuery, contagens } = fila
  const carregou = pendentesQuery.isSuccess
  const pedemAcao = contagens.atrasada + contagens.vencendo
  const linhas = fila.itens.filter((m) => filtro === 'todas' || situacaoDaPendente(m) === filtro).slice(0, MAXIMO_LINHAS)
  const emRota = new Map(veiculos.map((v) => [v.id, v.emRota]))

  const situacoes = [
    { rotulo: contagens.atrasada === 1 ? 'Atrasada' : 'Atrasadas', valor: contagens.atrasada, cor: 'var(--color-danger-barra)' },
    { rotulo: `Vencendo em até ${DESCRICAO_DA_FAIXA}`, valor: contagens.vencendo, cor: 'var(--color-warning-barra)' },
    { rotulo: 'Em dia', valor: contagens.emDia, cor: 'var(--color-emdia)' },
  ]

  return (
    <Bloco
      titulo="Manutenção da frota"
      acoes={
        <FiltroPilulas<FiltroDaFila>
          rotulo="Filtrar manutenções"
          valor={filtro}
          onMudar={setFiltro}
          opcoes={[
            { valor: 'todas', rotulo: 'Todas', quantidade: carregou ? fila.total : undefined },
            { valor: 'atrasada', rotulo: 'Atrasadas', quantidade: carregou ? contagens.atrasada : undefined },
            { valor: 'vencendo', rotulo: 'Vencendo', quantidade: carregou ? contagens.vencendo : undefined },
            { valor: 'emDia', rotulo: 'Em dia', quantidade: carregou ? contagens.emDia : undefined },
          ]}
        />
      }
    >
      <div className="grid grid-cols-1 gap-1.5 xl:grid-cols-[340px_minmax(0,1fr)]">
        <div className="card flex flex-col gap-4 p-[22px]">
          <div>
            <div className="text-[46px] leading-none font-semibold" style={{ letterSpacing: '-0.03em' }}>
              {carregou ? pedemAcao : '—'}
            </div>
            <div className="mt-2 text-lg leading-snug font-semibold">
              {carregou && pedemAcao === 0
                ? 'Tudo em dia'
                : pedemAcao === 1
                  ? 'manutenção pede ação agora'
                  : 'manutenções pedem ação agora'}
            </div>
          </div>
          {carregou && (
            <>
              <BarraDeComposicao
                altura={14}
                partes={situacoes.map((s) => ({ chave: s.rotulo, cor: s.cor, valor: s.valor }))}
              />
              <ul className="m-0 flex list-none flex-col gap-2.5 p-0">
                {situacoes.map((s) => (
                  <li key={s.rotulo} className="flex items-center gap-2.5">
                    <span className="ponto" style={{ background: s.cor }} />
                    <span className="flex-1">{s.rotulo}</span>
                    <strong className="tabular-nums">{s.valor}</strong>
                  </li>
                ))}
              </ul>
            </>
          )}
          <div className="mt-auto">
            <AvisoNoMeioDaRota rotas={rotas} pendentes={fila.itens} />
          </div>
        </div>

        <div className="card card-rolavel">
          <table className="table">
            <thead>
              <tr>
                <th>Veículo</th>
                <th>Manutenção</th>
                <th>Quanto falta</th>
                {podeEditar && <th style={{ textAlign: 'right' }}>Ação</th>}
              </tr>
            </thead>
            <tbody>
              <TableStates
                colSpan={podeEditar ? 4 : 3}
                pending={pendentesQuery.isPending}
                error={pendentesQuery.error}
                empty={carregou && linhas.length === 0}
                textoCarregando="Carregando manutenções…"
                textoErro="Não foi possível carregar as manutenções."
                textoVazio={
                  filtro === 'todas' ? 'Nenhuma manutenção agendada.' : 'Nenhuma manutenção nesta situação.'
                }
              />
              {linhas.map((m) => (
                <tr key={m.id}>
                  <td>
                    <IdentidadeDoVeiculo
                      nome={m.veiculoNome}
                      placa={m.veiculoPlaca}
                      detalhe={
                        emRota.has(m.veiculoId) ? (emRota.get(m.veiculoId) ? 'Em rota' : 'Disponível') : undefined
                      }
                    />
                  </td>
                  <td>
                    {m.tipoManutencaoNome}
                    <div style={{ color: mutedText }}>{previstaPara(m)}</div>
                  </td>
                  <td>
                    <QuantoFalta manutencao={m} intervalo={fila.intervalo(m)} />
                  </td>
                  {podeEditar && (
                    <td style={{ textAlign: 'right' }}>
                      <AcaoDaPendente manutencao={m} />
                    </td>
                  )}
                </tr>
              ))}
              <tr>
                <td colSpan={podeEditar ? 4 : 3}>
                  <Link to="/manutencoes" className="font-semibold">
                    Ver todas as manutenções
                  </Link>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </div>
    </Bloco>
  )
}

function DocumentosAVencer({ resumo }: { resumo: ResumoDocumentos }) {
  const total = resumo.vencidos + resumo.vencendo
  if (total === 0) return null

  return (
    <Bloco
      titulo="Documentos vencidos ou vencendo"
      acoes={
        <Link to="/documentos" className="pr-2 font-semibold">
          {total > resumo.urgentes.length ? `Ver todos (${total})` : 'Ver documentos'}
        </Link>
      }
    >
      <div className="card card-rolavel">
        <table className="table">
          <thead>
            <tr>
              <th>Documento</th>
              <th>De quem</th>
              <th>Vencimento</th>
              <th>Situação</th>
            </tr>
          </thead>
          <tbody>
            {resumo.urgentes.map((d) => (
              <tr key={d.id}>
                <td className="font-semibold">{nomeDoDocumento(d)}</td>
                <td>{donoDoDocumento(d)}</td>
                <td className="whitespace-nowrap">
                  {formatDate(d.dataVencimento)} <span style={{ color: mutedText }}>· {prazoDoDocumento(d.diasRestantes)}</span>
                </td>
                <td>
                  <span className={SITUACAO_DO_DOCUMENTO[d.situacao].classe}>{SITUACAO_DO_DOCUMENTO[d.situacao].rotulo}</span>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </Bloco>
  )
}

/** As esquecidas vêm na frente: o servidor manda a mais recente primeiro, e elas sumiriam do corte. */
function rotasParaMostrar(rotas: RotaResponse[]): RotaResponse[] {
  const esquecidas = rotas
    .filter((r) => diasEmAberto(r) >= DIAS_ALERTA_ROTA_ABERTA)
    .sort((a, b) => diasEmAberto(b) - diasEmAberto(a))
  return [...esquecidas, ...rotas.filter((r) => diasEmAberto(r) < DIAS_ALERTA_ROTA_ABERTA)].slice(0, MAXIMO_LINHAS)
}

function RotasEmAndamento({
  rotas,
  total,
  pending,
  error,
}: {
  rotas: RotaResponse[]
  total: number
  pending: boolean
  error: unknown
}) {
  return (
    <Bloco
      titulo="Rotas em andamento"
      acoes={
        <Link to="/rotas" className="pr-2 font-semibold">
          {total > MAXIMO_LINHAS ? `Ver todas (${total})` : 'Ver rotas'}
        </Link>
      }
    >
      <div className="card card-rolavel">
        <table className="table">
          <thead>
            <tr>
              <th>Motorista</th>
              <th>Trajeto</th>
              <th>Distância</th>
              <th>Desde</th>
            </tr>
          </thead>
          <tbody>
            <TableStates
              colSpan={4}
              pending={pending}
              error={error}
              empty={!pending && !error && rotas.length === 0}
              textoCarregando="Carregando rotas…"
              textoErro="Não foi possível carregar as rotas."
              textoVazio="Nenhuma rota em andamento."
            />
            {rotasParaMostrar(rotas).map((rota) => {
              const dias = diasEmAberto(rota)
              return (
                <tr key={rota.id}>
                  <td>
                    <IdentidadeDoVeiculo
                      nome={rota.nomeMotorista ?? `Motorista #${rota.codigoMotorista}`}
                      placa={rota.veiculoPlaca ?? `#${rota.codigoVeiculo}`}
                    />
                  </td>
                  <td>
                    {rota.enderecoPartida} <span style={{ color: mutedText }}>→</span> {rota.enderecoChegada}
                  </td>
                  <td className="whitespace-nowrap">
                    {rota.dataCalculoRota
                      ? `${formatDistancia(rota.distanciaMetros)} · ${formatDuracao(rota.duracaoEstimadaSegundos)}`
                      : '—'}
                  </td>
                  <td className="whitespace-nowrap">
                    {dias === 0 ? 'Hoje' : formatDate(rota.dataInicio)}
                    {dias >= DIAS_ALERTA_ROTA_ABERTA && <span className="tag tag-warning ml-2">há {dias} dias</span>}
                  </td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>
    </Bloco>
  )
}

export function DashboardPage() {
  const podeEditar = pode.editarManutencoes(useSession()?.role)
  const hoje = new Date()
  const mes = mesAteHoje(hoje)
  const comparacao = mesmoPeriodoDoMesPassado(hoje)
  const semestre = ultimosMeses(6, hoje)

  const veiculosQuery = useQuery({ queryKey: ['veiculos'], queryFn: veiculosApi.getAll })

  const rotasAtivasQuery = useQuery({
    queryKey: ['rotas', { ativo: true, tamanhoPagina: 100 }],
    queryFn: () => rotasApi.getAll({ ativo: true, pagina: 1, tamanhoPagina: 100 }),
  })

  const kmDoMesQuery = useQuery({
    queryKey: ['rotas', 'resumo', mes],
    queryFn: () => rotasApi.resumo(mes.de, mes.ate),
  })

  const custoDoMesQuery = useQuery({
    queryKey: ['custos', 'resumo', mes],
    queryFn: () => custosApi.resumo(mes),
  })

  const custoComparacaoQuery = useQuery({
    queryKey: ['custos', 'resumo', comparacao],
    queryFn: () => custosApi.resumo(comparacao),
  })

  const custoSemestreQuery = useQuery({
    queryKey: ['custos', 'resumo', semestre],
    queryFn: () => custosApi.resumo(semestre),
  })

  const documentosQuery = useQuery({ queryKey: ['documentos', 'resumo'], queryFn: documentosApi.resumo })

  const fila = useFilaDeManutencao()

  const consultas = [
    veiculosQuery,
    rotasAtivasQuery,
    kmDoMesQuery,
    custoDoMesQuery,
    custoComparacaoQuery,
    custoSemestreQuery,
    documentosQuery,
    fila.resumoQuery,
    fila.pendentesQuery,
  ]
  const atualizadoEm = Math.max(...consultas.map((q) => q.dataUpdatedAt))

  const veiculos = (veiculosQuery.data ?? []).filter((v) => v.ativo)
  const emRota = veiculos.filter((v) => v.emRota).length
  const rotasAtivas = rotasAtivasQuery.data?.itens ?? []
  const custoDoMes = custoDoMesQuery.data
  const custoComparacao = custoComparacaoQuery.data
  const kmDoMes = kmDoMesQuery.data
  const manutencoes = fila.resumoQuery.data

  const variacao = custoDoMes && custoComparacao ? variacaoPercentual(custoDoMes.total, custoComparacao.total) : null
  const custaram = (custoDoMes?.porVeiculo ?? []).filter((v) => v.total > 0)

  const subtitulo = atualizadoEm
    ? `${nomeDoMesCorrente(hoje)} · atualizado às ${new Date(atualizadoEm).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })}`
    : 'Carregando dados…'

  return (
    <AppLayout>
      <PageHeader
        titulo="Visão geral da frota"
        subtitulo={subtitulo}
      />

      <div className="bloco">
        <div className="card resumo">
          <div className="resumo-grade">
            <ColunaDoResumo
              rotulo="Custo do mês"
              valor={custoDoMes ? formatMoedaInteira(custoDoMes.total) : '—'}
              title={custoDoMes ? formatMoeda(custoDoMes.total) : undefined}
              itens={[
                { rotulo: 'Combustível', valor: custoDoMes ? formatMoedaInteira(custoDoMes.totalAbastecimento) : '—' },
                { rotulo: 'Manutenção', valor: custoDoMes ? formatMoedaInteira(custoDoMes.totalManutencao) : '—' },
                { rotulo: 'Despesas', valor: custoDoMes ? formatMoedaInteira(custoDoMes.totalDespesa) : '—' },
                {
                  rotulo: `vs. ${rotuloDoTrecho(comparacao)}`,
                  valor: variacao !== null ? formatVariacao(variacao) : custoComparacao ? 'nada lançado' : '—',
                  cor: variacao !== null ? corDaVariacao(variacao) : undefined,
                },
              ]}
            />
            <ColunaDoResumo
              rotulo="Frota agora"
              valor={veiculosQuery.isSuccess ? emRota : '—'}
              unidade={veiculosQuery.isSuccess ? `de ${veiculos.length} em rota` : undefined}
              itens={[
                { rotulo: 'Disponíveis', valor: veiculosQuery.isSuccess ? veiculos.length - emRota : '—' },
                { rotulo: 'Rotas encerradas no mês', valor: kmDoMes ? kmDoMes.quantidade : '—' },
                {
                  rotulo: 'Manutenção atrasada',
                  valor: manutencoes ? manutencoes.atrasadas : '—',
                  cor: manutencoes?.atrasadas ? 'var(--color-danger)' : undefined,
                },
                {
                  rotulo: 'Vencendo',
                  valor: manutencoes ? manutencoes.vencendo : '—',
                  cor: manutencoes?.vencendo ? 'var(--color-warning)' : undefined,
                },
              ]}
            />
            <ColunaDoResumo
              rotulo="Km rodado"
              valor={kmDoMes ? kmDoMes.kmTotal.toLocaleString('pt-BR') : '—'}
              unidade={kmDoMes ? 'km' : undefined}
              itens={[
                { rotulo: 'Custo por km', valor: custoDoMes ? formatCustoPorKm(custoDoMes.custoPorKm).replace('/km', '') : '—' },
                { rotulo: 'Consumo médio', valor: custoDoMes ? formatConsumo(custoDoMes.consumoMedio) : '—' },
                { rotulo: 'Rodado pelo odômetro', valor: custoDoMes ? formatKm(custoDoMes.kmOdometroTotal) : '—' },
              ]}
            />
          </div>
        </div>
      </div>

      <ManutencaoDaFrota fila={fila} rotas={rotasAtivas} veiculos={veiculos} podeEditar={podeEditar} />

      {documentosQuery.data && <DocumentosAVencer resumo={documentosQuery.data} />}
      {documentosQuery.isError && (
        <p className="aviso">Não foi possível carregar os documentos a vencer.</p>
      )}

      <Bloco titulo="Custo no tempo e por veículo">
        <div className="grid grid-cols-1 gap-1.5 xl:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)]">
          <div className="card p-[18px]">
            {custoSemestreQuery.isSuccess ? (
              <PainelCustoMensal
                titulo="Custo dos últimos 6 meses"
                acoes={
                  <Link to="/custos" className="font-semibold">
                    Ver em Custos
                  </Link>
                }
                meses={preencherMeses(custoSemestreQuery.data.porMes, semestre)}
                comparacaoParcial={
                  custoComparacao ? { total: custoComparacao.total, atual: mes, anterior: comparacao } : undefined
                }
                atualizando={custoSemestreQuery.isFetching}
                textoVazio="Nenhum custo lançado nos últimos 6 meses. Os abastecimentos, manutenções concluídas e despesas aparecem aqui conforme forem lançados."
              />
            ) : (
              <p className="m-0" style={{ color: custoSemestreQuery.isError ? 'var(--color-danger)' : mutedText }}>
                {custoSemestreQuery.isError ? 'Não foi possível carregar o custo por mês.' : 'Carregando custos…'}
              </p>
            )}
          </div>
          <RankingDeCusto
            titulo="Mais custaram no mês"
            descricao={
              custaram.length > MAXIMO_LINHAS
                ? `${MAXIMO_LINHAS} de ${custaram.length} veículos com custo`
                : 'Do maior para o menor'
            }
            itens={custaram.slice(0, MAXIMO_LINHAS).map((v) => ({
              id: v.veiculoId,
              nome: v.veiculoNome,
              placa: v.veiculoPlaca,
              valor: v.total,
              detalhe: v.custoPorKm != null ? formatCustoPorKm(v.custoPorKm) : undefined,
            }))}
            pending={custoDoMesQuery.isPending}
            erro={custoDoMesQuery.isError}
            textoVazio="Nenhum custo lançado no mês."
          />
        </div>
      </Bloco>

      <RotasEmAndamento
        rotas={rotasAtivas}
        total={rotasAtivasQuery.data?.total ?? 0}
        pending={rotasAtivasQuery.isPending}
        error={rotasAtivasQuery.error}
      />
    </AppLayout>
  )
}
