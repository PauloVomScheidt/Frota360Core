import { useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { despesasApi } from '../api/despesas'
import { tiposDespesaApi } from '../api/tiposDespesa'
import { motoristasApi } from '../api/motoristas'
import { veiculosApi } from '../api/veiculos'
import { mensagensDeErro } from '../api/errors'
import type {
  DespesaFiltro,
  DespesaRequest,
  DespesaResponse,
  MotoristaResponse,
  TipoDespesaResponse,
  VeiculoResponse,
} from '../api/types'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { AppLayout, ErrorList, PageHeader } from '../components/AppLayout'
import { BotaoExportar } from '../components/BotaoExportar'
import { CampoMoeda } from '../components/CampoMoeda'
import { IdentificarCondutor, type MultaIdentificada } from '../components/IdentificarCondutor'
import { OpcoesDeVeiculo } from '../components/OpcoesDeVeiculo'
import {
  ConfirmDialog,
  FiltroPeriodo,
  FormDialog,
  Paginacao,
  RowActions,
  SecaoCampos,
  TableStates,
} from '../components/Table'
import { useAcaoDeNavegacao } from '../lib/acaoDeNavegacao'
import { useExportacao } from '../lib/exportacao'
import { usePaginacaoServidor } from '../lib/paginacao'
import {
  agoraInputDataHora,
  formatDate,
  formatMoeda,
  formatMomento,
  hojeInputDate,
  paraInputDataHora,
  paraInputDate,
} from '../lib/format'
import { filtroDePeriodo, intervaloDoFiltro, type FiltroDePeriodo } from '../lib/periodo'

const mutedText = 'var(--color-text-muted)'

const FORM_VAZIO = {
  veiculoId: '',
  tipoDespesaId: '',
  motoristaId: '',
  valor: '',
  dataDespesa: '',
  dataOcorrencia: '',
  observacao: '',
}

type FormDespesa = typeof FORM_VAZIO

const exigeMotoristaNoTipo = (tipos: TipoDespesaResponse[], tipoDespesaId: string) =>
  tipos.find((t) => String(t.id) === tipoDespesaId)?.exigeMotorista ?? false

/** Só a despesa que tem responsável tem um momento a registrar; a já gravada continua editável. */
const pedeOcorrencia = (tipos: TipoDespesaResponse[], form: FormDespesa, editando: DespesaResponse | null) =>
  exigeMotoristaNoTipo(tipos, form.tipoDespesaId) || editando?.dataOcorrencia != null

function DespesaFormulario({
  editando,
  form,
  onFormChange,
  onSubmit,
  onCancelar,
  pending,
  erros,
  veiculos,
  tipos,
  motoristas,
}: {
  editando: DespesaResponse | null
  form: FormDespesa
  onFormChange: (form: FormDespesa) => void
  onSubmit: (e: FormEvent) => void
  onCancelar: () => void
  pending: boolean
  erros: string[]
  veiculos: VeiculoResponse[]
  tipos: TipoDespesaResponse[]
  motoristas: MotoristaResponse[]
}) {
  const exigeMotorista = exigeMotoristaNoTipo(tipos, form.tipoDespesaId)

  return (
    <FormDialog
      titulo={editando ? 'Corrigir despesa' : 'Nova despesa'}
      descricao={
        editando
          ? `Corrigindo a despesa de ${formatMoeda(editando.valor)} em ${formatDate(editando.dataDespesa)}.`
          : undefined
      }
      textoConfirmar={editando ? 'Salvar alterações' : 'Lançar'}
      textoPendente="Salvando…"
      largura={760}
      pending={pending}
      erros={erros}
      onSubmit={onSubmit}
      onCancelar={onCancelar}
    >
      <SecaoCampos titulo="Despesa">
        <div className="field">
          <label htmlFor="veiculoDespesa">Veículo</label>
          <select
            id="veiculoDespesa"
            className="input"
            required
            value={form.veiculoId}
            onChange={(e) => onFormChange({ ...form, veiculoId: e.target.value })}
          >
            <option value="">Selecione…</option>
            <OpcoesDeVeiculo veiculos={veiculos} />
          </select>
        </div>

        <div className="field">
          <label htmlFor="tipoDespesa">Tipo</label>
          <select
            id="tipoDespesa"
            className="input"
            required
            value={form.tipoDespesaId}
            onChange={(e) => onFormChange({ ...form, tipoDespesaId: e.target.value })}
          >
            <option value="">Selecione…</option>
            {tipos.map((t) => (
              <option key={t.id} value={t.id}>
                {t.nome}
              </option>
            ))}
          </select>
        </div>

        <div className="field">
          <label htmlFor="motoristaDespesa">{exigeMotorista ? 'Motorista' : 'Motorista (opcional)'}</label>
          <select
            id="motoristaDespesa"
            className="input"
            required={exigeMotorista}
            value={form.motoristaId}
            onChange={(e) => onFormChange({ ...form, motoristaId: e.target.value })}
          >
            <option value="">{exigeMotorista ? 'Selecione…' : 'Não atribuída'}</option>
            {motoristas.map((m) => (
              <option key={m.id} value={m.id}>
                {m.nome}
              </option>
            ))}
          </select>
        </div>

        <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
          {exigeMotorista
            ? 'Este tipo exige o motorista responsável.'
            : 'O motorista é opcional para este tipo de despesa.'}{' '}
          Em <strong style={{ color: 'var(--color-text)' }}>Tipos de despesa</strong> se define quais
          tipos o exigem e quais aparecem no seletor.
        </p>
      </SecaoCampos>

      <SecaoCampos titulo="Lançamento">
        <CampoMoeda
          id="valorDespesa"
          rotulo="Valor (R$)"
          required
          valor={form.valor}
          onChange={(valor) => onFormChange({ ...form, valor })}
        />

        <div className="field">
          <label htmlFor="dataDespesa">Data</label>
          <input
            id="dataDespesa"
            className="input"
            type="date"
            required
            max={hojeInputDate()}
            value={form.dataDespesa}
            onChange={(e) => onFormChange({ ...form, dataDespesa: e.target.value })}
          />
        </div>

        {pedeOcorrencia(tipos, form, editando) && (
          <div className="field">
            <label htmlFor="dataOcorrencia">Data e hora da infração (opcional)</label>
            <input
              id="dataOcorrencia"
              className="input"
              type="datetime-local"
              max={agoraInputDataHora()}
              value={form.dataOcorrencia}
              onChange={(e) => onFormChange({ ...form, dataOcorrencia: e.target.value })}
            />
          </div>
        )}

        <div className="field campo-largo">
          <label htmlFor="observacaoDespesa">Observação (opcional)</label>
          <input
            id="observacaoDespesa"
            className="input"
            type="text"
            maxLength={500}
            placeholder="Ex.: praça de pedágio da BR-116"
            value={form.observacao}
            onChange={(e) => onFormChange({ ...form, observacao: e.target.value })}
          />
        </div>
      </SecaoCampos>
    </FormDialog>
  )
}

function FiltrosDespesa({
  veiculos,
  tipos,
  motoristas,
  filtroVeiculo,
  filtroTipo,
  filtroMotorista,
  periodo,
  temFiltro,
  onFiltroVeiculoChange,
  onFiltroTipoChange,
  onFiltroMotoristaChange,
  onPeriodoChange,
  onLimpar,
}: {
  veiculos: VeiculoResponse[]
  tipos: TipoDespesaResponse[]
  motoristas: MotoristaResponse[]
  filtroVeiculo: string
  filtroTipo: string
  filtroMotorista: string
  periodo: FiltroDePeriodo
  temFiltro: boolean
  onFiltroVeiculoChange: (valor: string) => void
  onFiltroTipoChange: (valor: string) => void
  onFiltroMotoristaChange: (valor: string) => void
  onPeriodoChange: (valor: FiltroDePeriodo) => void
  onLimpar: () => void
}) {
  return (
    <div className="card card-solto card-filtros">
      <div className="field w-[220px]">
        <label htmlFor="filtroVeiculoDespesa">Veículo</label>
        <select
          id="filtroVeiculoDespesa"
          className="input"
          value={filtroVeiculo}
          onChange={(e) => onFiltroVeiculoChange(e.target.value)}
        >
          <option value="">Toda a frota</option>
          <OpcoesDeVeiculo veiculos={veiculos} />
        </select>
      </div>

      <div className="field w-[190px]">
        <label htmlFor="filtroTipoDespesa">Tipo</label>
        <select
          id="filtroTipoDespesa"
          className="input"
          value={filtroTipo}
          onChange={(e) => onFiltroTipoChange(e.target.value)}
        >
          <option value="">Todos os tipos</option>
          {tipos.map((t) => (
            <option key={t.id} value={t.id}>
              {t.nome}
            </option>
          ))}
        </select>
      </div>

      <div className="field w-[210px]">
        <label htmlFor="filtroMotoristaDespesa">Motorista</label>
        <select
          id="filtroMotoristaDespesa"
          className="input"
          value={filtroMotorista}
          onChange={(e) => onFiltroMotoristaChange(e.target.value)}
        >
          <option value="">Todos os motoristas</option>
          {motoristas.map((m) => (
            <option key={m.id} value={m.id}>
              {m.nome}
            </option>
          ))}
        </select>
      </div>

      <FiltroPeriodo valor={periodo} onMudar={onPeriodoChange} id="filtroPeriodoDespesa" />

      {temFiltro && (
        <button
          type="button"
          className="btn btn-secondary"
          onClick={onLimpar}
        >
          Limpar filtros
        </button>
      )}
    </div>
  )
}

export function DespesasPage() {
  const queryClient = useQueryClient()
  const user = useSession()
  const podeLancar = pode.lancarDespesa(user?.role)
  const podeExcluir = pode.excluir(user?.role)

  const [aberto, setAberto] = useState(false)
  const [identificando, setIdentificando] = useState(false)
  const [editando, setEditando] = useState<DespesaResponse | null>(null)
  const [form, setForm] = useState(FORM_VAZIO)
  const [erros, setErros] = useState<string[]>([])
  const [paraExcluir, setParaExcluir] = useState<DespesaResponse | null>(null)
  const [errosExclusao, setErrosExclusao] = useState<string[]>([])

  const [filtroVeiculo, setFiltroVeiculo] = useState('')
  const [filtroTipo, setFiltroTipo] = useState('')
  const [filtroMotorista, setFiltroMotorista] = useState('')
  const [periodo, setPeriodo] = useState<FiltroDePeriodo>(filtroDePeriodo('30dias'))

  const intervalo = intervaloDoFiltro(periodo)
  const paginacao = usePaginacaoServidor()

  /** O recorte da tela, sem paginação — é ele que o resumo do rodapé também usa. */
  const recorte: DespesaFiltro = {
    veiculoId: filtroVeiculo === '' ? undefined : Number(filtroVeiculo),
    tipoDespesaId: filtroTipo === '' ? undefined : Number(filtroTipo),
    motoristaId: filtroMotorista === '' ? undefined : Number(filtroMotorista),
    de: intervalo.de,
    ate: intervalo.ate,
  }

  const filtro: DespesaFiltro = {
    ...recorte,
    pagina: paginacao.pagina,
    tamanhoPagina: paginacao.tamanhoPagina,
  }

  const despesasQuery = useQuery({
    queryKey: ['despesas', filtro],
    queryFn: () => despesasApi.getAll(filtro),
  })

  /**
   * O `tfoot` "N lançamentos · Total: R$ X" vem do servidor, somando o **filtro inteiro**.
   * A chave carrega só o `recorte`: virar de página não a invalida.
   */
  const resumoQuery = useQuery({
    queryKey: ['despesas', 'resumo', recorte],
    queryFn: () => despesasApi.resumo(recorte),
  })

  const exportacao = useExportacao(() => despesasApi.exportar(recorte))
  const veiculosQuery = useQuery({ queryKey: ['veiculos'], queryFn: veiculosApi.getAll })
  const motoristasQuery = useQuery({ queryKey: ['motoristas'], queryFn: motoristasApi.getAll })

  // Só os ativos: tipo aposentado não recebe lançamento novo (a API devolve 422).
  const tiposQuery = useQuery({
    queryKey: ['tiposDespesa', 'ativos'],
    queryFn: () => tiposDespesaApi.getAll(true),
  })

  /** O valor lançado aqui é uma das três origens que a tela de custos soma. */
  function invalidar() {
    queryClient.invalidateQueries({ queryKey: ['despesas'] })
    queryClient.invalidateQueries({ queryKey: ['custos'] })
  }

  const salvarMutation = useMutation({
    mutationFn: () => {
      const corpo: DespesaRequest = {
        veiculoId: Number(form.veiculoId),
        tipoDespesaId: Number(form.tipoDespesaId),
        motoristaId: form.motoristaId === '' ? null : Number(form.motoristaId),
        valor: Number(form.valor),
        dataDespesa: form.dataDespesa,
        dataOcorrencia: (pedeOcorrencia(tipos, form, editando) && form.dataOcorrencia) || null,
        observacao: form.observacao.trim() === '' ? null : form.observacao.trim(),
      }
      // Diferente do abastecimento, a correção alcança todos os campos.
      return editando === null ? despesasApi.create(corpo) : despesasApi.update(editando.id, corpo)
    },
    onSuccess: () => {
      fecharForm()
      invalidar()
    },
    onError: (error) =>
      setErros(
        mensagensDeErro(
          error,
          editando ? 'Não foi possível salvar as alterações.' : 'Não foi possível lançar a despesa.',
        ),
      ),
  })

  const excluirMutation = useMutation({
    mutationFn: (id: number) => despesasApi.remove(id),
    onSuccess: (_, id) => {
      setParaExcluir(null)
      setErrosExclusao([])
      if (editando?.id === id) fecharForm()
      invalidar()
    },
    onError: (error) => setErrosExclusao(mensagensDeErro(error, 'Não foi possível excluir a despesa.')),
  })

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    salvarMutation.mutate()
  }

  function abrirCadastro() {
    setEditando(null)
    // "Hoje" de quando o formulário abre, não de quando a tela carregou.
    setForm({ ...FORM_VAZIO, dataDespesa: hojeInputDate() })
    setErros([])
    setAberto(true)
  }

  function lancarMulta(multa: MultaIdentificada) {
    const comResponsavel = tipos.filter((t) => t.exigeMotorista)
    setIdentificando(false)
    setEditando(null)
    setForm({
      ...FORM_VAZIO,
      ...multa,
      tipoDespesaId: comResponsavel.length === 1 ? String(comResponsavel[0].id) : '',
      dataDespesa: hojeInputDate(),
    })
    setErros([])
    setAberto(true)
  }

  function abrirEdicao(despesa: DespesaResponse) {
    setEditando(despesa)
    setForm({
      veiculoId: String(despesa.veiculoId),
      tipoDespesaId: String(despesa.tipoDespesaId),
      motoristaId: despesa.motoristaId == null ? '' : String(despesa.motoristaId),
      valor: String(despesa.valor),
      dataDespesa: paraInputDate(despesa.dataDespesa),
      dataOcorrencia: paraInputDataHora(despesa.dataOcorrencia),
      observacao: despesa.observacao ?? '',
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

  function limparFiltros() {
    setFiltroVeiculo('')
    setFiltroTipo('')
    setFiltroMotorista('')
    setPeriodo(filtroDePeriodo('todos'))
    paginacao.resetar()
  }

  const dados = despesasQuery.data
  const despesas = dados?.itens ?? []
  const tipos = tiposQuery.data ?? []
  const temFiltro = filtroVeiculo !== '' || filtroTipo !== '' || filtroMotorista !== '' || periodo.periodo !== 'todos'
  const mostrarAcoes = podeLancar || podeExcluir
  const colunas = mostrarAcoes ? 7 : 6

  // ⚠️ Contagem e total do **filtro inteiro**, vindos do servidor. Somar `despesas` (a
  // página) faria os dois números mudarem a cada virada de página.
  const resumo = resumoQuery.data

  // Sem tipo cadastrado não há o que selecionar — o aviso evita o 422 sem explicação.
  const semTipos = tiposQuery.isSuccess && tipos.length === 0

  useAcaoDeNavegacao((acao) => {
    if (acao.tipo === 'lancar' && podeLancar) abrirCadastro()
  })

  return (
    <AppLayout>
      <PageHeader
        titulo="Despesas"
        subtitulo="Custos avulsos da frota: pedágio, multa, IPVA, seguro, licenciamento. Entram na tela de custos junto com abastecimentos e manutenções."
        acoes={
          <>
            <BotaoExportar exportacao={exportacao} />
            {podeLancar && (
              <button type="button" className="btn btn-secondary" onClick={() => setIdentificando(true)}>
                Identificar condutor
              </button>
            )}
            {podeLancar && (
              <button
                type="button"
                className="btn btn-primary"
                onClick={abrirCadastro}
                disabled={semTipos}
              >
                Nova despesa
              </button>
            )}
          </>
        }
      />

      <ErrorList mensagens={exportacao.erros} />

      {semTipos && (
        <p className="aviso">
          Nenhum tipo de despesa ativo — cadastre um em "Tipos de despesa" antes de lançar.
        </p>
      )}

      {identificando && (
        <IdentificarCondutor
          veiculos={veiculosQuery.data ?? []}
          motoristas={motoristasQuery.data ?? []}
          onLancarMulta={semTipos ? undefined : lancarMulta}
          onFechar={() => setIdentificando(false)}
        />
      )}

      {aberto && podeLancar && (editando || !semTipos) && (
        <DespesaFormulario
          editando={editando}
          form={form}
          onFormChange={setForm}
          onSubmit={handleSubmit}
          onCancelar={fecharForm}
          pending={salvarMutation.isPending}
          erros={erros}
          veiculos={veiculosQuery.data ?? []}
          tipos={tipos}
          motoristas={motoristasQuery.data ?? []}
        />
      )}

      <FiltrosDespesa
        veiculos={veiculosQuery.data ?? []}
        tipos={tipos}
        motoristas={motoristasQuery.data ?? []}
        filtroVeiculo={filtroVeiculo}
        filtroTipo={filtroTipo}
        filtroMotorista={filtroMotorista}
        periodo={periodo}
        temFiltro={temFiltro}
        onFiltroVeiculoChange={(v) => {
          setFiltroVeiculo(v)
          paginacao.resetar()
        }}
        onFiltroTipoChange={(v) => {
          setFiltroTipo(v)
          paginacao.resetar()
        }}
        onFiltroMotoristaChange={(v) => {
          setFiltroMotorista(v)
          paginacao.resetar()
        }}
        onPeriodoChange={(v) => {
          setPeriodo(v)
          paginacao.resetar()
        }}
        onLimpar={limparFiltros}
      />

      <div className="card card-solto card-rolavel">
        <table className="table">
          <thead>
            <tr>
              <th>Data</th>
              <th>Veículo</th>
              <th>Tipo</th>
              <th>Motorista</th>
              <th>Valor</th>
              <th>Observação</th>
              {mostrarAcoes && <th style={{ textAlign: 'right' }}>Ações</th>}
            </tr>
          </thead>
          <tbody>
            <TableStates
              colSpan={colunas}
              pending={despesasQuery.isPending}
              error={despesasQuery.error}
              empty={despesasQuery.isSuccess && despesas.length === 0}
              textoCarregando="Carregando despesas…"
              textoErro="Não foi possível carregar as despesas."
              textoVazio={
                temFiltro
                  ? 'Nenhuma despesa para os filtros escolhidos.'
                  : 'Nenhuma despesa lançada ainda.'
              }
            />
            {despesas.map((d) => (
              <tr key={d.id}>
                <td>{formatDate(d.dataDespesa)}</td>
                <td className="font-semibold">
                  {d.veiculoPlaca}
                  <div className="text-sm font-normal" style={{ color: mutedText }}>
                    {d.veiculoNome}
                  </div>
                </td>
                <td>
                  {d.tipoDespesaNome}
                  {d.dataOcorrencia && (
                    <div className="text-sm" style={{ color: mutedText }}>
                      infração em {formatMomento(d.dataOcorrencia)}
                    </div>
                  )}
                </td>
                <td>{d.motoristaNome ?? '—'}</td>
                <td className="font-semibold">{formatMoeda(d.valor)}</td>
                <td style={{ color: mutedText }}>{d.observacao || '—'}</td>
                {mostrarAcoes && (
                  <td>
                    <RowActions
                      descricao={`a despesa de ${formatMoeda(d.valor)}`}
                      onEditar={podeLancar ? () => abrirEdicao(d) : undefined}
                      onExcluir={
                        podeExcluir
                          ? () => {
                              setErrosExclusao([])
                              setParaExcluir(d)
                            }
                          : undefined
                      }
                    />
                  </td>
                )}
              </tr>
            ))}
          </tbody>
          {resumo && resumo.quantidade > 0 && (
            <tfoot>
              <tr>
                <td colSpan={4} style={{ color: mutedText }}>
                  {resumo.quantidade} {resumo.quantidade === 1 ? 'lançamento' : 'lançamentos'}
                </td>
                <td className="font-semibold">
                  Total: <strong>{formatMoeda(resumo.valorTotal)}</strong>
                </td>
                <td colSpan={mostrarAcoes ? 2 : 1} />
              </tr>
            </tfoot>
          )}
        </table>
      </div>

      <Paginacao {...paginacao.props(dados)} pending={despesasQuery.isFetching} />

      {paraExcluir && (
        <ConfirmDialog
          titulo="Excluir despesa"
          mensagem={`A despesa de ${formatMoeda(paraExcluir.valor)} (${paraExcluir.tipoDespesaNome}) do veículo ${paraExcluir.veiculoPlaca} será removida e sairá do total de custos.`}
          pending={excluirMutation.isPending}
          erros={errosExclusao}
          onConfirmar={() => excluirMutation.mutate(paraExcluir.id)}
          onCancelar={() => {
            setParaExcluir(null)
            setErrosExclusao([])
          }}
        />
      )}
    </AppLayout>
  )
}
