import { useMemo, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { custosApi } from '../api/custos'
import { manutencoesApi } from '../api/manutencoes'
import { tiposManutencaoApi } from '../api/tiposManutencao'
import { veiculosApi } from '../api/veiculos'
import { mensagensDeErro } from '../api/errors'
import type {
  ConcluirManutencaoRequest,
  ManutencaoFiltro,
  ManutencaoRequest,
  ManutencaoResponse,
  SituacaoPendenteApi,
  TipoManutencaoResponse,
  VeiculoResponse,
} from '../api/types'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { AppLayout, ErrorList, PageHeader } from '../components/AppLayout'
import { BotaoExportar } from '../components/BotaoExportar'
import { CamposDaProximaManutencao } from '../components/CamposDaProximaManutencao'
import { CampoMoeda } from '../components/CampoMoeda'
import { LoteDeManutencao } from '../components/LoteDeManutencao'
import { OpcoesDeVeiculo } from '../components/OpcoesDeVeiculo'
import { Bloco, ColunaDoResumo, FiltroPilulas, IdentidadeDoVeiculo, QuantoFalta } from '../components/Blocos'
import { CustoDeManutencao } from '../components/CustoDeManutencao'
import {
  ConfirmDialog,
  FiltroPeriodo,
  FormDialog,
  Paginacao,
  RowActions,
  SecaoCampos,
  TableStates,
} from '../components/Table'
import { useExportacao } from '../lib/exportacao'
import { usePaginacao, usePaginacaoServidor } from '../lib/paginacao'
import { useRecorteDaUrl } from '../lib/conferencia'
import { useAcaoDeNavegacao } from '../lib/acaoDeNavegacao'
import { useFilaDeManutencao } from '../lib/filaDeManutencao'
import { formatDate, formatKm, formatMoeda, formatMoedaInteira, hojeInputDate, paraInputDate } from '../lib/format'
import { DESCRICAO_DA_FAIXA, situacaoDaPendente, type SituacaoPendente } from '../lib/manutencao'
import { filtroDePeriodo, intervaloDoFiltro, mesAteHoje, type FiltroDePeriodo } from '../lib/periodo'
import { preverManutencao } from '../lib/previsaoDeManutencao'
import {
  descreverIntervalo,
  resolverProxima,
  type EscolhaDaProxima,
  type ProximaResolvida,
} from '../lib/proximaManutencao'
import { veiculosParaLancar } from '../lib/veiculo'
import { kmOuNulo, vencimentoExigido } from '../lib/vencimento'

const mutedText = 'var(--color-text-muted)'

interface FormularioManutencao {
  veiculoId: string
  tipoManutencaoId: string
  /** Nulos enquanto o usuário não digita: o campo acompanha a sugestão. */
  quilometragemPrevista: string | null
  dataPrevista: string | null
  observacao: string
}

const FORM_VAZIO: FormularioManutencao = {
  veiculoId: '',
  tipoManutencaoId: '',
  quilometragemPrevista: null,
  dataPrevista: null,
  observacao: '',
}

const CONCLUSAO_VAZIA = {
  quilometragemRealizada: '',
  dataRealizacao: '',
  custo: '',
  observacao: '',
}

type FormularioConclusao = typeof CONCLUSAO_VAZIA

/** Modal de agendamento/edição — o mesmo formulário para as duas ações, o id decide o verbo. */
function ManutencaoFormulario({
  editando,
  form,
  sugestao,
  onFormChange,
  onSubmit,
  onCancelar,
  pending,
  erros,
  veiculos,
  tipos,
}: {
  editando: ManutencaoResponse | null
  form: FormularioManutencao
  sugestao: ReturnType<typeof preverManutencao> | null
  onFormChange: (form: FormularioManutencao) => void
  onSubmit: (e: FormEvent) => void
  onCancelar: () => void
  pending: boolean
  erros: string[]
  veiculos: VeiculoResponse[]
  tipos: TipoManutencaoResponse[]
}) {
  const quilometragemPrevista = form.quilometragemPrevista ?? sugestao?.quilometragemPrevista ?? ''
  const dataPrevista = form.dataPrevista ?? sugestao?.dataPrevista ?? ''
  const exigido = vencimentoExigido(
    tipos.find((t) => t.id === Number(form.tipoManutencaoId)),
    { quilometragemPrevista, dataPrevista },
  )

  return (
    <FormDialog
      titulo={editando ? 'Editar manutenção' : 'Nova manutenção'}
      descricao={
        editando
          ? `Editando a manutenção de ${editando.tipoManutencaoNome} do veículo ${editando.veiculoPlaca}.`
          : undefined
      }
      textoConfirmar={editando ? 'Salvar alterações' : 'Agendar'}
      textoPendente="Salvando…"
      largura={760}
      pending={pending}
      erros={erros}
      onSubmit={onSubmit}
      onCancelar={onCancelar}
    >
      <SecaoCampos titulo="Manutenção">
        <div className="field">
          <label htmlFor="veiculoId">Veículo</label>
          <select
            id="veiculoId"
            className="input"
            required
            value={form.veiculoId}
            onChange={(e) => onFormChange({ ...form, veiculoId: e.target.value })}
          >
            <option value="">Selecione…</option>
            {veiculos.map((v) => (
              <option key={v.id} value={v.id}>
                {v.placa} — {v.nomeVeiculo} ({formatKm(v.quilometragem)})
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="tipoManutencaoId">Tipo</label>
          <select
            id="tipoManutencaoId"
            className="input"
            required
            value={form.tipoManutencaoId}
            onChange={(e) => onFormChange({ ...form, tipoManutencaoId: e.target.value })}
          >
            <option value="">Selecione…</option>
            {tipos.map((t) => (
              <option key={t.id} value={t.id}>
                {t.nome}
                {descreverIntervalo(t) ? ` (a cada ${descreverIntervalo(t)})` : ''}
              </option>
            ))}
          </select>
        </div>
      </SecaoCampos>

      <SecaoCampos titulo="Vencimento">
        <div className="field">
          <label htmlFor="quilometragemPrevista">Quilometragem prevista{exigido.kmOpcional && ' (opcional)'}</label>
          <input
            id="quilometragemPrevista"
            className="input"
            type="number"
            min={1}
            max={2000000}
            required={exigido.km}
            placeholder="0"
            value={quilometragemPrevista}
            onChange={(e) => onFormChange({ ...form, quilometragemPrevista: e.target.value })}
          />
        </div>
        <div className="field">
          <label htmlFor="dataPrevista">Prazo{exigido.prazoOpcional && ' (opcional)'}</label>
          <input
            id="dataPrevista"
            className="input"
            type="date"
            // No agendamento novo a API recusa data no passado; na edição, permite replanejar.
            min={editando ? undefined : hojeInputDate()}
            required={exigido.prazo}
            value={dataPrevista}
            onChange={(e) => onFormChange({ ...form, dataPrevista: e.target.value })}
          />
        </div>
        <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
          {exigido.explicacao}
          {sugestao?.origem && ` ${sugestao.origem}`}
        </p>
      </SecaoCampos>

      <SecaoCampos titulo="Observação">
        <div className="field campo-largo">
          <label htmlFor="observacao">Observação (opcional)</label>
          <input
            id="observacao"
            className="input"
            type="text"
            maxLength={500}
            placeholder="Ex.: levar filtro sobressalente"
            value={form.observacao}
            onChange={(e) => onFormChange({ ...form, observacao: e.target.value })}
          />
        </div>
      </SecaoCampos>
    </FormDialog>
  )
}

type Aba = 'todas' | SituacaoPendente | 'historico'

const SITUACAO_NA_API: Record<SituacaoPendente, SituacaoPendenteApi> = {
  atrasada: 'Atrasada',
  vencendo: 'Vencendo',
  emDia: 'EmDia',
}

interface AcoesDaLinha {
  onEditar?: (m: ManutencaoResponse) => void
  onConcluir?: (m: ManutencaoResponse) => void
  onExcluir?: (m: ManutencaoResponse) => void
}

function descreverParaAcao(m: ManutencaoResponse): string {
  return `a manutenção de ${m.tipoManutencaoNome} do veículo ${m.veiculoPlaca}`
}

function CelulaDaManutencao({ manutencao }: { manutencao: ManutencaoResponse }) {
  return (
    <td>
      {manutencao.tipoManutencaoNome}
      {manutencao.observacao && <div style={{ color: mutedText }}>{manutencao.observacao}</div>}
    </td>
  )
}

function TabelaDaFila({
  fila,
  linhas,
  aba,
  onEditar,
  onConcluir,
  onExcluir,
}: {
  fila: ReturnType<typeof useFilaDeManutencao>
  linhas: ManutencaoResponse[]
  aba: Aba
} & AcoesDaLinha) {
  const mostrarAcoes = Boolean(onEditar || onConcluir || onExcluir)
  const { pendentesQuery } = fila

  return (
    <table className="table">
      <thead>
        <tr>
          <th>Veículo</th>
          <th>Manutenção</th>
          <th>Prevista para</th>
          <th>Quanto falta</th>
          {mostrarAcoes && <th style={{ textAlign: 'right' }}>Ações</th>}
        </tr>
      </thead>
      <tbody>
        <TableStates
          colSpan={mostrarAcoes ? 5 : 4}
          pending={pendentesQuery.isPending}
          error={pendentesQuery.error}
          empty={pendentesQuery.isSuccess && linhas.length === 0}
          textoCarregando="Carregando manutenções…"
          textoErro="Não foi possível carregar as manutenções."
          textoVazio={aba === 'todas' ? 'Nenhuma manutenção agendada.' : 'Nenhuma manutenção nesta situação.'}
        />
        {linhas.map((m) => {
          const semKm = m.quilometragemPrevista == null
          const vencidaPelaData = m.atrasada && (semKm || (m.kmRestantes ?? 0) > 0)
          return (
            <tr key={m.id}>
              <td>
                <IdentidadeDoVeiculo
                  nome={m.veiculoNome}
                  placa={m.veiculoPlaca}
                  detalhe={formatKm(m.quilometragemAtualVeiculo)}
                />
              </td>
              <CelulaDaManutencao manutencao={m} />
              <td className="whitespace-nowrap">
                {m.quilometragemPrevista != null && formatKm(m.quilometragemPrevista)}
                <div style={{ color: vencidaPelaData ? 'var(--color-danger)' : semKm ? undefined : mutedText }}>
                  {m.dataPrevista ? `até ${formatDate(m.dataPrevista)}` : 'sem data limite'}
                </div>
              </td>
              <td>
                <QuantoFalta manutencao={m} intervalo={fila.intervalo(m)} />
              </td>
              {mostrarAcoes && (
                <td>
                  <div className="flex items-center justify-end gap-1">
                    {onConcluir && (
                      <button
                        type="button"
                        className={`btn btn-p ${situacaoDaPendente(m) === 'emDia' ? 'btn-secondary' : 'btn-primary'}`}
                        onClick={() => onConcluir(m)}
                      >
                        Concluir
                      </button>
                    )}
                    <RowActions
                      descricao={descreverParaAcao(m)}
                      onEditar={onEditar && (() => onEditar(m))}
                      onExcluir={onExcluir && (() => onExcluir(m))}
                    />
                  </div>
                </td>
              )}
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}

function TabelaDoHistorico({
  manutencoes,
  mostrarCusto,
  temFiltro,
  pending,
  error,
  isSuccess,
  onCorrigir,
  onExcluir,
}: {
  manutencoes: ManutencaoResponse[]
  mostrarCusto: boolean
  temFiltro: boolean
  pending: boolean
  error: unknown
  isSuccess: boolean
  onCorrigir?: (m: ManutencaoResponse) => void
  onExcluir?: (m: ManutencaoResponse) => void
}) {
  const mostrarAcoes = Boolean(onCorrigir || onExcluir)

  return (
    <table className="table">
      <thead>
        <tr>
          <th>Veículo</th>
          <th>Manutenção</th>
          <th>Concluída em</th>
          <th>Quilometragem</th>
          {mostrarCusto && <th>Custo</th>}
          {mostrarAcoes && <th style={{ textAlign: 'right' }}>Ações</th>}
        </tr>
      </thead>
      <tbody>
        <TableStates
          colSpan={4 + Number(mostrarCusto) + Number(mostrarAcoes)}
          pending={pending}
          error={error}
          empty={isSuccess && manutencoes.length === 0}
          textoCarregando="Carregando histórico…"
          textoErro="Não foi possível carregar o histórico."
          textoVazio={
            temFiltro ? 'Nenhuma manutenção concluída com esses filtros.' : 'Nenhuma manutenção concluída ainda.'
          }
        />
        {manutencoes.map((m) => (
          <tr key={m.id}>
            <td>
              <IdentidadeDoVeiculo nome={m.veiculoNome} placa={m.veiculoPlaca} />
            </td>
            <CelulaDaManutencao manutencao={m} />
            <td>{formatDate(m.dataRealizacao)}</td>
            <td>{m.quilometragemRealizada != null ? formatKm(m.quilometragemRealizada) : '—'}</td>
            {mostrarCusto && (
              <td>{m.custo != null ? formatMoeda(m.custo) : <span className="tag tag-warning">Sem custo</span>}</td>
            )}
            {mostrarAcoes && (
              <td>
                <div className="flex items-center justify-end gap-1">
                  {onCorrigir && (
                    <button type="button" className="btn btn-p btn-secondary" onClick={() => onCorrigir(m)}>
                      Corrigir
                    </button>
                  )}
                  <RowActions descricao={descreverParaAcao(m)} onExcluir={onExcluir && (() => onExcluir(m))} />
                </div>
              </td>
            )}
          </tr>
        ))}
      </tbody>
    </table>
  )
}

function ResumoDasManutencoes({
  fila,
  gestao,
}: {
  fila: ReturnType<typeof useFilaDeManutencao>
  gestao: boolean
}) {
  const hoje = new Date()
  const mes = mesAteHoje(hoje)
  const filtro = { status: 'Realizada' as const, ...mes, pagina: 1, tamanhoPagina: 1 }
  const concluidasQuery = useQuery({
    queryKey: ['manutencoes', filtro],
    queryFn: () => manutencoesApi.getAll(filtro),
  })
  const filtroDeCusto = { origem: 'Manutencao' as const, ...mes }
  const custoQuery = useQuery({
    queryKey: ['custos', 'resumo', filtroDeCusto],
    queryFn: () => custosApi.resumo(filtroDeCusto),
    enabled: gestao,
  })

  const carregou = fila.pendentesQuery.isSuccess
  const { contagens } = fila

  return (
    <div className="bloco">
      <div className="card resumo">
        <div className="resumo-grade resumo-grade-estreita">
          <ColunaDoResumo
            rotulo="Atrasadas"
            cor="var(--color-danger-barra)"
            valor={carregou ? contagens.atrasada : '—'}
            detalhe="passaram do km ou da data"
          />
          <ColunaDoResumo
            rotulo="Vencendo"
            cor="var(--color-warning-barra)"
            valor={carregou ? contagens.vencendo : '—'}
            detalhe={`faltam até ${DESCRICAO_DA_FAIXA}`}
          />
          <ColunaDoResumo
            rotulo="Em dia"
            cor="var(--color-emdia)"
            valor={carregou ? contagens.emDia : '—'}
            detalhe="agendadas"
          />
          <ColunaDoResumo
            rotulo={`Concluídas em ${hoje.toLocaleDateString('pt-BR', { month: 'long' })}`}
            cor="var(--color-success-texto)"
            valor={concluidasQuery.data?.total ?? '—'}
            detalhe={custoQuery.data ? formatMoedaInteira(custoQuery.data.total) : 'até hoje'}
          />
        </div>
      </div>
    </div>
  )
}

/** Quilometragem, data, custo e observação da execução — ao concluir a pendente ou ao corrigir a concluída. */
function ConclusaoManutencaoFormulario({
  paraConcluir,
  form,
  proxima,
  onFormChange,
  onProximaChange,
  onSubmit,
  onCancelar,
  pending,
  erros,
}: {
  paraConcluir: ManutencaoResponse
  form: FormularioConclusao
  /** Nula quando não há o que oferecer: correção, tipo aposentado ou veículo inativo. */
  proxima: ProximaResolvida | null
  onFormChange: (form: FormularioConclusao) => void
  onProximaChange: (mudanca: EscolhaDaProxima) => void
  onSubmit: (e: FormEvent) => void
  onCancelar: () => void
  pending: boolean
  erros: string[]
}) {
  const corrigindo = paraConcluir.status === 'Realizada'

  return (
    <FormDialog
      titulo={corrigindo ? 'Corrigir conclusão' : 'Concluir manutenção'}
      descricao={`${paraConcluir.tipoManutencaoNome} — ${paraConcluir.veiculoPlaca} (${paraConcluir.veiculoNome}). Se a quilometragem informada for maior que a atual do veículo, o odômetro dele é atualizado.`}
      textoConfirmar={corrigindo ? 'Salvar alterações' : 'Concluir'}
      textoPendente={corrigindo ? 'Salvando…' : 'Concluindo…'}
      pending={pending}
      erros={erros}
      onSubmit={onSubmit}
      onCancelar={onCancelar}
    >
      <SecaoCampos>
        <div className="field">
          <label htmlFor="quilometragemRealizada">Quilometragem realizada</label>
          <input
            id="quilometragemRealizada"
            className="input"
            type="number"
            min={1}
            max={2000000}
            required
            autoFocus
            value={form.quilometragemRealizada}
            onChange={(e) => onFormChange({ ...form, quilometragemRealizada: e.target.value })}
          />
        </div>
        <div className="field">
          <label htmlFor="dataRealizacao">Data da realização</label>
          <input
            id="dataRealizacao"
            className="input"
            type="date"
            required
            // A API recusa data futura (com margem de 1 dia por causa do fuso).
            max={hojeInputDate()}
            value={form.dataRealizacao}
            onChange={(e) => onFormChange({ ...form, dataRealizacao: e.target.value })}
          />
        </div>
        <CampoMoeda
          id="custo"
          rotulo="Custo (opcional)"
          valor={form.custo}
          onChange={(custo) => onFormChange({ ...form, custo })}
        />
        <div className="field campo-largo">
          <label htmlFor="observacaoConclusao">Observação (opcional)</label>
          <input
            id="observacaoConclusao"
            className="input"
            type="text"
            maxLength={500}
            placeholder="Ex.: trocado filtro junto"
            value={form.observacao}
            onChange={(e) => onFormChange({ ...form, observacao: e.target.value })}
          />
        </div>
      </SecaoCampos>

      {proxima && (
        <CamposDaProximaManutencao
          proxima={proxima}
          quilometragemRealizada={form.quilometragemRealizada}
          dataRealizacao={form.dataRealizacao}
          onMudar={onProximaChange}
        />
      )}
    </FormDialog>
  )
}

/**
 * Todo o estado, as consultas, as mutations e os handlers da tela — nada de JSX.
 * Extraído à parte (fix sugerido pelo React Doctor para `no-giant-component`:
 * "lift shared data fetching and effects into custom hooks") porque é isto,
 * mais as seções já extraídas acima, que fazia a função da página passar de
 * 300 linhas. `ManutencoesPage` abaixo só consome o retorno e monta a árvore.
 */
function useManutencoesController() {
  const queryClient = useQueryClient()
  const user = useSession()
  const podeCadastrar = pode.editarManutencoes(user?.role)
  const podeGerenciarTipos = pode.editarTiposManutencao(user?.role)
  const podeExcluir = pode.excluir(user?.role)
  const gestao = pode.verCustos(user?.role)

  const daUrl = useRecorteDaUrl()
  const [filtroVeiculo, setFiltroVeiculo] = useState(daUrl.veiculo)
  const [semCusto, setSemCusto] = useState(daUrl.semCusto && gestao)
  const [aba, setAba] = useState<Aba>(semCusto ? 'historico' : 'todas')
  const [periodo, setPeriodo] = useState<FiltroDePeriodo>(daUrl.periodo)

  const [aberto, setAberto] = useState(false)
  const [editando, setEditando] = useState<ManutencaoResponse | null>(null)
  const [form, setForm] = useState(FORM_VAZIO)
  const [erros, setErros] = useState<string[]>([])

  const [paraConcluir, setParaConcluir] = useState<ManutencaoResponse | null>(null)
  const [formConclusao, setFormConclusao] = useState(CONCLUSAO_VAZIA)
  const [escolhaDaProxima, setEscolhaDaProxima] = useState<EscolhaDaProxima>({})
  const [errosConclusao, setErrosConclusao] = useState<string[]>([])

  const [paraExcluir, setParaExcluir] = useState<ManutencaoResponse | null>(null)
  const [errosExclusao, setErrosExclusao] = useState<string[]>([])

  // O período vira `de`/`ate` aqui: a API não conhece "últimos 7 dias".
  const { de, ate } = intervaloDoFiltro(periodo)

  const paginacao = usePaginacaoServidor()

  const filtro: ManutencaoFiltro = {
    veiculoId: filtroVeiculo === '' ? undefined : Number(filtroVeiculo),
    status: 'Realizada',
    de,
    ate,
    semCusto: semCusto || undefined,
    pagina: paginacao.pagina,
    tamanhoPagina: paginacao.tamanhoPagina,
  }

  const temFiltro = filtroVeiculo !== '' || (aba === 'historico' && (semCusto || periodo.periodo !== 'todos'))

  const filaDaFrota = useFilaDeManutencao()
  const fila = useFilaDeManutencao(filtro.veiculoId)
  const historicoQuery = useQuery({
    queryKey: ['manutencoes', filtro],
    queryFn: () => manutencoesApi.getAll(filtro),
    enabled: aba === 'historico',
  })
  const veiculosQuery = useQuery({ queryKey: ['veiculos'], queryFn: veiculosApi.getAll })
  // Só os ativos: um tipo aposentado no POST resulta em 422. O motorista não lê o catálogo (403).
  const tiposQuery = useQuery({
    queryKey: ['tiposManutencao', 'ativos'],
    queryFn: () => tiposManutencaoApi.getAll(true),
    enabled: gestao,
  })

  const veiculos = veiculosQuery.data ?? []
  const veiculosDoFormulario = veiculosParaLancar(veiculos, editando?.veiculoId)
  const tipos = tiposQuery.data ?? []

  // Memoizados sobre `*.data` (e não sobre os arrays com fallback `?? []`, que mudam
  // de identidade a cada render) — os mapas alimentam a sugestão de quilometragem.
  const veiculoPorId = useMemo(
    () => new Map((veiculosQuery.data ?? []).map((v) => [v.id, v])),
    [veiculosQuery.data],
  )
  const tipoPorId = useMemo(
    () => new Map((tiposQuery.data ?? []).map((t) => [t.id, t])),
    [tiposQuery.data],
  )

  // Consulta própria do veículo: a fila da tela pode estar cortada no teto de 100.
  const pendentesDoVeiculo = useFilaDeManutencao(paraConcluir?.veiculoId).itens
  const tipoDaConclusao = paraConcluir ? tipoPorId.get(paraConcluir.tipoManutencaoId) : undefined
  const proxima =
    paraConcluir?.status === 'Pendente' && tipoDaConclusao && veiculoPorId.get(paraConcluir.veiculoId)?.ativo
      ? resolverProxima(
          escolhaDaProxima,
          formConclusao,
          tipoDaConclusao,
          pendentesDoVeiculo.find(
            (m) =>
              m.id !== paraConcluir.id &&
              m.veiculoId === paraConcluir.veiculoId &&
              m.tipoManutencaoId === paraConcluir.tipoManutencaoId,
          ),
        )
      : null

  const exportacao = useExportacao(() =>
    manutencoesApi.exportar({
      veiculoId: filtro.veiculoId,
      ...(aba === 'historico'
        ? { status: 'Realizada', de, ate, semCusto: semCusto || undefined }
        : { status: 'Pendente', situacao: aba === 'todas' ? undefined : SITUACAO_NA_API[aba] }),
    }),
  )

  const veiculoDoForm = veiculoPorId.get(Number(form.veiculoId))
  const tipoDoForm = tipoPorId.get(Number(form.tipoManutencaoId))
  const ultimaQuery = useQuery({
    queryKey: ['manutencoes', 'ultima', veiculoDoForm?.id, tipoDoForm?.id],
    queryFn: () => manutencoesApi.ultima(veiculoDoForm!.id, tipoDoForm!.id),
    enabled: aberto && !editando && Boolean(veiculoDoForm && (tipoDoForm?.intervaloKm || tipoDoForm?.intervaloMeses)),
  })
  const sugestao =
    !editando && veiculoDoForm && tipoDoForm && ultimaQuery.data !== undefined
      ? preverManutencao(veiculoDoForm.quilometragem, tipoDoForm, ultimaQuery.data, hojeInputDate())
      : null

  // Cadastro e edição compartilham o mesmo formulário: o id decide o verbo HTTP.
  const salvarMutation = useMutation({
    mutationFn: ({ id, body }: { id: number | null; body: ManutencaoRequest }) =>
      id === null ? manutencoesApi.create(body) : manutencoesApi.update(id, body),
    onSuccess: () => {
      fecharForm()
      queryClient.invalidateQueries({ queryKey: ['manutencoes'] })
      // Editar pode trocar o veículo de uma manutenção já concluída, e com ele o veículo
      // a que o custo é atribuído.
      queryClient.invalidateQueries({ queryKey: ['custos'] })
    },
    onError: (error) =>
      setErros(
        mensagensDeErro(
          error,
          editando ? 'Não foi possível salvar as alterações.' : 'Não foi possível agendar a manutenção.',
        ),
      ),
  })

  const concluirMutation = useMutation({
    mutationFn: ({ manutencao, body }: { manutencao: ManutencaoResponse; body: ConcluirManutencaoRequest }) =>
      manutencao.status === 'Realizada'
        ? manutencoesApi.corrigirConclusao(manutencao.id, body)
        : manutencoesApi.concluir(manutencao.id, body),
    onSuccess: () => {
      fecharConclusao()
      queryClient.invalidateQueries({ queryKey: ['manutencoes'] })
      // Concluir ou corrigir pode ter avançado o odômetro do veículo, o que muda `atrasada` e
      // `kmRestantes` das outras manutenções dele — e a quilometragem na tela de veículos.
      queryClient.invalidateQueries({ queryKey: ['veiculos'] })
      queryClient.invalidateQueries({ queryKey: ['rotas', 'intervalos'] })
      // É aqui que o custo da manutenção entra no sistema.
      queryClient.invalidateQueries({ queryKey: ['custos'] })
    },
    onError: (error, { manutencao }) =>
      setErrosConclusao(
        mensagensDeErro(
          error,
          manutencao.status === 'Realizada'
            ? 'Não foi possível corrigir a conclusão.'
            : 'Não foi possível concluir a manutenção.',
        ),
      ),
  })

  const excluirMutation = useMutation({
    mutationFn: (id: number) => manutencoesApi.remove(id),
    onSuccess: (_, id) => {
      setParaExcluir(null)
      setErrosExclusao([])
      if (editando?.id === id) fecharForm()
      queryClient.invalidateQueries({ queryKey: ['manutencoes'] })
      // Excluir uma manutenção concluída tira o custo dela do total.
      queryClient.invalidateQueries({ queryKey: ['custos'] })
    },
    onError: (error) => setErrosExclusao(mensagensDeErro(error, 'Não foi possível excluir a manutenção.')),
  })

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    salvarMutation.mutate({
      id: editando?.id ?? null,
      body: {
        veiculoId: Number(form.veiculoId),
        tipoManutencaoId: Number(form.tipoManutencaoId),
        quilometragemPrevista: kmOuNulo(form.quilometragemPrevista ?? sugestao?.quilometragemPrevista),
        dataPrevista: (form.dataPrevista ?? sugestao?.dataPrevista) || null,
        observacao: form.observacao.trim() || null,
      },
    })
  }

  function handleConcluir(e: FormEvent) {
    e.preventDefault()
    if (!paraConcluir) return
    concluirMutation.mutate({
      manutencao: paraConcluir,
      body: {
        quilometragemRealizada: Number(formConclusao.quilometragemRealizada),
        dataRealizacao: formConclusao.dataRealizacao,
        custo: formConclusao.custo === '' ? null : Number(formConclusao.custo),
        observacao: formConclusao.observacao.trim() || null,
        ...(proxima?.agendar && {
          proxima: {
            quilometragemPrevista: kmOuNulo(proxima.quilometragemPrevista),
            dataPrevista: proxima.dataPrevista || null,
          },
        }),
      },
    })
  }

  function abrirCadastro() {
    setEditando(null)
    setForm(FORM_VAZIO)
    setErros([])
    setAberto(true)
  }

  function abrirEdicao(m: ManutencaoResponse) {
    setEditando(m)
    setForm({
      veiculoId: String(m.veiculoId),
      tipoManutencaoId: String(m.tipoManutencaoId),
      quilometragemPrevista: String(m.quilometragemPrevista ?? ''),
      dataPrevista: paraInputDate(m.dataPrevista),
      observacao: m.observacao ?? '',
    })
    setErros([])
    setAberto(true)
  }

  function fecharForm() {
    setAberto(false)
    setEditando(null)
    setForm(FORM_VAZIO)
    setErros([])
  }

  function abrirConclusao(m: ManutencaoResponse) {
    setParaConcluir(m)
    setFormConclusao({
      // O km atual do veículo é o palpite mais próximo do real.
      quilometragemRealizada: String(m.quilometragemAtualVeiculo),
      dataRealizacao: hojeInputDate(),
      custo: '',
      observacao: m.observacao ?? '',
    })
    setEscolhaDaProxima({})
    setErrosConclusao([])
  }

  function abrirCorrecao(m: ManutencaoResponse) {
    setParaConcluir(m)
    setFormConclusao({
      quilometragemRealizada: String(m.quilometragemRealizada ?? ''),
      dataRealizacao: paraInputDate(m.dataRealizacao),
      custo: m.custo == null ? '' : String(m.custo),
      observacao: m.observacao ?? '',
    })
    setErrosConclusao([])
  }

  function fecharConclusao() {
    setParaConcluir(null)
    setFormConclusao(CONCLUSAO_VAZIA)
    setErrosConclusao([])
  }

  const semVeiculos = veiculosQuery.isSuccess && !veiculos.some((v) => v.ativo)
  const semTipos = tiposQuery.isSuccess && tipos.length === 0
  const semCadastrosBase = semVeiculos || semTipos

  useAcaoDeNavegacao((acao) => {
    if (!podeCadastrar) return
    if (acao.tipo === 'lancar') abrirCadastro()
    else if (acao.tipo === 'concluir') abrirConclusao(acao.manutencao)
    else abrirEdicao(acao.manutencao)
  })

  return {
    podeCadastrar,
    podeGerenciarTipos,
    podeExcluir,
    filtroVeiculo,
    setFiltroVeiculo,
    aba,
    setAba,
    gestao,
    filaDaFrota,
    fila,
    historicoQuery,
    periodo,
    setPeriodo,
    semCusto,
    setSemCusto,
    aberto,
    editando,
    form,
    setForm,
    erros,
    paraConcluir,
    formConclusao,
    setFormConclusao,
    proxima,
    mudarProxima: (mudanca: EscolhaDaProxima) => setEscolhaDaProxima((atual) => ({ ...atual, ...mudanca })),
    exportacao,
    errosConclusao,
    paraExcluir,
    errosExclusao,
    setErrosExclusao,
    setParaExcluir,
    temFiltro,
    paginacao,
    veiculos,
    veiculosDoFormulario,
    tipos,
    sugestao,
    salvarMutation,
    concluirMutation,
    excluirMutation,
    handleSubmit,
    handleConcluir,
    abrirCadastro,
    abrirEdicao,
    fecharForm,
    abrirConclusao,
    abrirCorrecao,
    fecharConclusao,
    semTipos,
    semCadastrosBase,
  }
}

export function ManutencoesPage() {
  const c = useManutencoesController()
  const [loteAberto, setLoteAberto] = useState(false)
  const paginaDaFila = usePaginacao(c.fila.itens.filter((m) => c.aba === 'todas' || situacaoDaPendente(m) === c.aba))
  const contagem = (valor: number) => (c.fila.pendentesQuery.isSuccess ? valor : undefined)
  const onExcluir = c.podeExcluir
    ? (m: ManutencaoResponse) => {
        c.setErrosExclusao([])
        c.setParaExcluir(m)
      }
    : undefined

  return (
    <AppLayout>
      <PageHeader
        titulo="Manutenções"
        subtitulo="Manutenção preventiva da frota. A fila começa pelo que é mais urgente."
        acoes={
          <>
            {c.gestao && <BotaoExportar exportacao={c.exportacao} />}
            {c.podeCadastrar && (
              <button
                type="button"
                className="btn btn-secondary"
                onClick={() => setLoteAberto(true)}
                disabled={c.semCadastrosBase}
              >
                Lançar em lote
              </button>
            )}
            {c.podeCadastrar && (
              <button
                type="button"
                className="btn btn-primary"
                onClick={c.abrirCadastro}
                disabled={c.semCadastrosBase}
                title={
                  c.semCadastrosBase
                    ? 'É preciso ter ao menos um veículo e um tipo de manutenção ativos.'
                    : undefined
                }
              >
                Nova manutenção
              </button>
            )}
          </>
        }
      />

      <ErrorList mensagens={c.exportacao.erros} />

      {/*
        Empresas provisionadas antes da manutenção preventiva não receberam o catálogo
        padrão — sem tipo cadastrado o seletor viria vazio, então o aviso é explícito.
      */}
      {c.semTipos && (
        <div className="aviso aviso-info">
          <strong>Nenhum tipo de manutenção ativo.</strong> O catálogo de tipos é o que alimenta o
          seletor de agendamento.{' '}
          {c.podeGerenciarTipos ? (
            <Link to="/tipos-manutencao">Cadastre o primeiro tipo</Link>
          ) : (
            'Peça a um administrador ou supervisor para cadastrar o primeiro.'
          )}
        </div>
      )}

      {c.aberto && c.podeCadastrar && (c.editando || !c.semCadastrosBase) && (
        <ManutencaoFormulario
          editando={c.editando}
          form={c.form}
          onFormChange={c.setForm}
          sugestao={c.sugestao}
          onSubmit={c.handleSubmit}
          onCancelar={c.fecharForm}
          pending={c.salvarMutation.isPending}
          erros={c.erros}
          veiculos={c.veiculosDoFormulario}
          tipos={c.tipos}
        />
      )}

      {loteAberto && <LoteDeManutencao tipos={c.tipos} veiculos={c.veiculos} onFechar={() => setLoteAberto(false)} />}

      <ResumoDasManutencoes fila={c.filaDaFrota} gestao={c.gestao} />

      <Bloco
        titulo="Fila de manutenção"
        nota={
          c.aba !== 'historico' &&
          c.fila.incompleta &&
          `Mostrando ${c.fila.itens.length} de ${c.fila.total} pendentes. Filtre por veículo para ver as demais.`
        }
        acoes={
          <FiltroPilulas<Aba>
            rotulo="Situação"
            valor={c.aba}
            onMudar={(aba) => {
              c.setAba(aba)
              c.paginacao.resetar()
            }}
            opcoes={[
              { valor: 'todas', rotulo: 'Todas', quantidade: contagem(c.fila.total) },
              { valor: 'atrasada', rotulo: 'Atrasadas', quantidade: contagem(c.fila.contagens.atrasada) },
              { valor: 'vencendo', rotulo: 'Vencendo', quantidade: contagem(c.fila.contagens.vencendo) },
              { valor: 'emDia', rotulo: 'Em dia', quantidade: contagem(c.fila.contagens.emDia) },
              { valor: 'historico', rotulo: 'Histórico' },
            ]}
          />
        }
      >
        <div className="card card-rolavel">
          <div className="card-filtros">
            <div className="field w-[260px] max-w-full">
              <label htmlFor="filtroVeiculo">Filtrar por veículo</label>
              <select
                id="filtroVeiculo"
                className="input"
                value={c.filtroVeiculo}
                onChange={(e) => {
                  c.setFiltroVeiculo(e.target.value)
                  c.paginacao.resetar()
                }}
              >
                <option value="">Todos os veículos</option>
                <OpcoesDeVeiculo veiculos={c.veiculos} />
              </select>
            </div>
            {c.aba === 'historico' && (
              <FiltroPeriodo
                valor={c.periodo}
                onMudar={(v) => {
                  c.setPeriodo(v)
                  c.paginacao.resetar()
                }}
              />
            )}
            {c.aba === 'historico' && c.gestao && (
              <div className="field w-[180px] max-w-full">
                <label htmlFor="filtroCusto">Custo</label>
                <select
                  id="filtroCusto"
                  className="input"
                  value={c.semCusto ? 'semCusto' : ''}
                  onChange={(e) => {
                    c.setSemCusto(e.target.value !== '')
                    c.paginacao.resetar()
                  }}
                >
                  <option value="">Todos</option>
                  <option value="semCusto">Sem custo</option>
                </select>
              </div>
            )}
            {c.temFiltro && (
              <button
                type="button"
                className="btn btn-secondary"
                onClick={() => {
                  c.setFiltroVeiculo('')
                  c.setPeriodo(filtroDePeriodo('todos'))
                  c.setSemCusto(false)
                  c.paginacao.resetar()
                }}
              >
                Limpar filtros
              </button>
            )}
          </div>
          {c.aba === 'historico' ? (
            <TabelaDoHistorico
              manutencoes={c.historicoQuery.data?.itens ?? []}
              // A API zera o custo para o motorista: a coluna seria uma fileira de traços.
              mostrarCusto={c.gestao}
              temFiltro={c.temFiltro}
              pending={c.historicoQuery.isPending}
              error={c.historicoQuery.error}
              isSuccess={c.historicoQuery.isSuccess}
              onCorrigir={c.podeCadastrar ? c.abrirCorrecao : undefined}
              onExcluir={onExcluir}
            />
          ) : (
            <TabelaDaFila
              fila={c.fila}
              linhas={paginaDaFila.itensDaPagina}
              aba={c.aba}
              onConcluir={c.podeCadastrar ? c.abrirConclusao : undefined}
              onEditar={c.podeCadastrar ? c.abrirEdicao : undefined}
              onExcluir={onExcluir}
            />
          )}
        </div>
      </Bloco>

      {c.aba === 'historico' ? (
        <Paginacao {...c.paginacao.props(c.historicoQuery.data)} pending={c.historicoQuery.isFetching} />
      ) : (
        <Paginacao {...paginaDaFila} pending={c.fila.pendentesQuery.isFetching} />
      )}

      {c.gestao && <CustoDeManutencao />}

      {c.paraConcluir && (
        <ConclusaoManutencaoFormulario
          paraConcluir={c.paraConcluir}
          form={c.formConclusao}
          proxima={c.proxima}
          onProximaChange={c.mudarProxima}
          onFormChange={c.setFormConclusao}
          onSubmit={c.handleConcluir}
          onCancelar={c.fecharConclusao}
          pending={c.concluirMutation.isPending}
          erros={c.errosConclusao}
        />
      )}

      {c.paraExcluir && (
        <ConfirmDialog
          titulo="Excluir manutenção"
          mensagem={`A manutenção de ${c.paraExcluir.tipoManutencaoNome} do veículo ${c.paraExcluir.veiculoPlaca} será removida. Esta ação não pode ser desfeita.`}
          pending={c.excluirMutation.isPending}
          erros={c.errosExclusao}
          // Non-null seguro: só renderiza dentro do `c.paraExcluir &&` acima — TS não
          // propaga o narrowing de uma propriedade de objeto para dentro do closure.
          onConfirmar={() => c.excluirMutation.mutate(c.paraExcluir!.id)}
          onCancelar={() => {
            c.setParaExcluir(null)
            c.setErrosExclusao([])
          }}
        />
      )}
    </AppLayout>
  )
}
