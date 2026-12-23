import { useMemo, useRef, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { rotasApi } from '../api/rotas'
import { motoristasApi } from '../api/motoristas'
import { veiculosApi } from '../api/veiculos'
import { mensagensDeErro } from '../api/errors'
import type {
  CriarRotaRequest,
  EncerrarRotaRequest,
  MotoristaResponse,
  RotaResponse,
  VeiculoResponse,
} from '../api/types'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { AppLayout, PageHeader } from '../components/AppLayout'
import { Bloco, FiltroPilulas } from '../components/Blocos'
import {
  ConfirmDialog,
  FormDialog,
  Paginacao,
  RowActions,
  SecaoCampos,
  TableStates,
} from '../components/Table'
import { useAcaoDeNavegacao } from '../lib/acaoDeNavegacao'
import { usePaginacaoServidor } from '../lib/paginacao'
import { CheckIcon } from '../components/icons'
import { agoraInputDataHora, formatKm, formatMomento, paraInputDataHora } from '../lib/format'
import { statusDaRota } from '../lib/rota'
import { veiculosParaLancar } from '../lib/veiculo'
import { TrajetoRota } from '../components/TrajetoRota'

const mutedText = 'var(--color-text-muted)'

const FORM_VAZIO = {
  enderecoPartida: '',
  enderecoChegada: '',
  // `null` explícito, e não 0: (0,0) é um ponto real no Atlântico. Ausência de
  // coordenada é o estado de quem digitou o endereço sem escolher da lista.
  latitudePartida: null as number | null,
  longitudePartida: null as number | null,
  latitudeChegada: null as number | null,
  longitudeChegada: null as number | null,
  // Preenchidos por POST /rota/calcular quando os dois pontos têm coordenada.
  distanciaMetros: null as number | null,
  duracaoEstimadaSegundos: null as number | null,
  polylineCodificada: null as string | null,
  codigoMotorista: '',
  codigoVeiculo: '',
  dataInicio: '',
  kmInicial: '',
}

const ENCERRAMENTO_VAZIO = {
  kmFinal: '',
  dataFim: '',
}

type FormularioRota = typeof FORM_VAZIO
type FormularioEncerramento = typeof ENCERRAMENTO_VAZIO

/** Modal de cadastro/edição — o mesmo formulário para as duas ações, o id decide o verbo. */
function RotaFormulario({
  editando,
  form,
  onFormChange,
  onAplicarVeiculo,
  onSubmit,
  onCancelar,
  pending,
  erros,
  motoristas,
  veiculos,
}: {
  editando: RotaResponse | null
  form: FormularioRota
  onFormChange: (form: FormularioRota) => void
  onAplicarVeiculo: (codigoVeiculo: string) => void
  onSubmit: (e: FormEvent) => void
  onCancelar: () => void
  pending: boolean
  erros: string[]
  motoristas: MotoristaResponse[]
  veiculos: VeiculoResponse[]
}) {
  // Motorista rebaixado some de GET /motorista, mas a rota continua sendo dele: sem esta opção
  // o select cairia em "Selecione…" e só salvaria reatribuindo o histórico a outra pessoa.
  const motoristaForaDaLista =
    editando && !motoristas.some((m) => m.id === editando.codigoMotorista) ? editando : null

  // Rota encerrada é histórico: corrigir o veículo dela não coloca ninguém em rota.
  const ocupado = (v: VeiculoResponse) =>
    v.emRota && (!editando || (editando.ativo && v.id !== editando.codigoVeiculo))

  return (
    <FormDialog
      titulo={editando ? 'Editar rota' : 'Nova rota'}
      descricao={
        editando ? `Editando a rota ${editando.enderecoPartida} → ${editando.enderecoChegada}.` : undefined
      }
      textoConfirmar={editando ? 'Salvar alterações' : 'Cadastrar'}
      textoPendente="Salvando…"
      largura={760}
      pending={pending}
      erros={erros}
      onSubmit={onSubmit}
      onCancelar={onCancelar}
    >
      <SecaoCampos titulo="Trajeto">
        <TrajetoRota
          form={form}
          onFormChange={(trajeto) => onFormChange({ ...form, ...trajeto })}
        />
        <div className="field">
          <label htmlFor="dataInicio">Início</label>
          <input
            id="dataInicio"
            className="input"
            type="datetime-local"
            required
            value={form.dataInicio}
            onChange={(e) => onFormChange({ ...form, dataInicio: e.target.value })}
          />
        </div>
      </SecaoCampos>

      <SecaoCampos titulo="Motorista e veículo">
        <div className="field">
          <label htmlFor="codigoMotorista">Motorista</label>
          <select
            id="codigoMotorista"
            className="input"
            required
            value={form.codigoMotorista}
            onChange={(e) => onFormChange({ ...form, codigoMotorista: e.target.value })}
          >
            <option value="">Selecione…</option>
            {motoristaForaDaLista && (
              <option value={motoristaForaDaLista.codigoMotorista}>
                {motoristaForaDaLista.nomeMotorista ?? `#${motoristaForaDaLista.codigoMotorista}`} (não é mais
                motorista)
              </option>
            )}
            {motoristas.map((m) => (
              <option key={m.id} value={m.id}>
                {m.nome}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="codigoVeiculo">Veículo</label>
          <select
            id="codigoVeiculo"
            className="input"
            required
            value={form.codigoVeiculo}
            onChange={(e) => onAplicarVeiculo(e.target.value)}
          >
            <option value="">Selecione…</option>
            {veiculos.map((v) => (
              <option key={v.id} value={v.id} disabled={ocupado(v)}>
                {v.placa} — {v.nomeVeiculo} ({formatKm(v.quilometragem)}){ocupado(v) && ' — em rota'}
              </option>
            ))}
          </select>
        </div>
        {/* Hodômetro de abertura: só na criação — o PUT não altera esse número. */}
        {!editando && (
          <div className="field">
            <label htmlFor="kmInicial">Quilometragem inicial</label>
            <input
              id="kmInicial"
              className="input"
              type="number"
              min={0}
              max={2000000}
              required
              placeholder="0"
              value={form.kmInicial}
              onChange={(e) => onFormChange({ ...form, kmInicial: e.target.value })}
            />
          </div>
        )}
        {!editando && (
          <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
            A quilometragem inicial já vem sugerida com o odômetro atual do veículo. Ela não pode
            ser menor que esse número — e, se for maior, o odômetro do veículo é atualizado já na
            abertura da rota. O encerramento é feito depois, pela ação "Encerrar" na linha da rota.
          </p>
        )}
      </SecaoCampos>
    </FormDialog>
  )
}

type FiltroDeSituacao = 'todas' | 'abertas' | 'encerradas'

const ATIVO_DO_FILTRO: Record<FiltroDeSituacao, boolean | undefined> = {
  todas: undefined,
  abertas: true,
  encerradas: false,
}

const TEXTO_VAZIO: Record<FiltroDeSituacao, string> = {
  todas: 'Nenhuma rota cadastrada ainda.',
  abertas: 'Nenhuma rota aberta.',
  encerradas: 'Nenhuma rota encerrada.',
}

/** A tabela — situação de cada rota e as ações por linha (encerrar/editar/excluir). */
function TabelaRotas({
  rotas,
  textoVazio,
  colunas,
  mostrarAcoes,
  podeCadastrar,
  podeExcluir,
  pending,
  error,
  isSuccess,
  onEncerrar,
  onEditar,
  onExcluir,
}: {
  rotas: RotaResponse[]
  textoVazio: string
  colunas: number
  mostrarAcoes: boolean
  podeCadastrar: boolean
  podeExcluir: boolean
  pending: boolean
  error: unknown
  isSuccess: boolean
  onEncerrar: (rota: RotaResponse) => void
  onEditar: (rota: RotaResponse) => void
  onExcluir: (rota: RotaResponse) => void
}) {
  return (
    <div className="card card-rolavel">
      <table className="table">
        <thead>
          <tr>
            <th>Partida → Chegada</th>
            <th>Motorista</th>
            <th>Veículo</th>
            <th>Início</th>
            <th>Fim</th>
            <th>Quilometragem</th>
            <th>Status</th>
            {mostrarAcoes && <th style={{ textAlign: 'right' }}>Ações</th>}
          </tr>
        </thead>
        <tbody>
          <TableStates
            colSpan={colunas}
            pending={pending}
            error={error}
            empty={isSuccess && rotas.length === 0}
            textoCarregando="Carregando rotas…"
            textoErro="Não foi possível carregar as rotas."
            textoVazio={textoVazio}
          />
          {rotas.map((rota) => {
            const status = statusDaRota(rota)
            return (
              <tr key={rota.id}>
                <td className="celula-endereco font-semibold">
                  {rota.enderecoPartida} → {rota.enderecoChegada}
                </td>
                {/* Desnormalizado: um motorista rebaixado sai da lista, mas a rota
                    dele continua identificada. */}
                <td>{rota.nomeMotorista ?? `#${rota.codigoMotorista}`}</td>
                <td>{rota.veiculoPlaca ?? `#${rota.codigoVeiculo}`}</td>
                <td>{formatMomento(rota.dataInicio)}</td>
                <td>{formatMomento(rota.dataFim)}</td>
                <td>
                  {/* `kmPercorrido` só existe depois do encerramento; antes, mostramos a abertura. */}
                  <div>{rota.kmPercorrido != null ? formatKm(rota.kmPercorrido) : '—'}</div>
                  <div className="text-sm" style={{ color: mutedText }}>
                    {rota.kmFinal != null
                      ? `${formatKm(rota.kmInicial)} → ${formatKm(rota.kmFinal)}`
                      : `desde ${formatKm(rota.kmInicial)}`}
                  </div>
                </td>
                <td>
                  <span className={status.classe}>{status.rotulo}</span>
                </td>
                {mostrarAcoes && (
                  <td>
                    <div className="flex items-center justify-end gap-1">
                      {/* Encerrar só vale em rota ativa — o resto é histórico. */}
                      {podeCadastrar && rota.ativo && (
                        <button
                          type="button"
                          className="btn btn-secondary btn-p"
                          onClick={() => onEncerrar(rota)}
                        >
                          <CheckIcon size={14} />
                          Encerrar
                        </button>
                      )}
                      <RowActions
                        descricao={`a rota ${rota.enderecoPartida} → ${rota.enderecoChegada}`}
                        onEditar={podeCadastrar ? () => onEditar(rota) : undefined}
                        onExcluir={podeExcluir ? () => onExcluir(rota) : undefined}
                      />
                    </div>
                  </td>
                )}
              </tr>
            )
          })}
        </tbody>
      </table>
    </div>
  )
}

/** Diálogo de encerramento — quilometragem final e data de chegada. */
function EncerramentoRotaFormulario({
  paraEncerrar,
  placa,
  form,
  onFormChange,
  onSubmit,
  onCancelar,
  pending,
  erros,
}: {
  paraEncerrar: RotaResponse
  placa: string
  form: FormularioEncerramento
  onFormChange: (form: FormularioEncerramento) => void
  onSubmit: (e: FormEvent) => void
  onCancelar: () => void
  pending: boolean
  erros: string[]
}) {
  return (
    <FormDialog
      titulo="Encerrar rota"
      descricao={`${paraEncerrar.enderecoPartida} → ${paraEncerrar.enderecoChegada} — ${placa}, aberta em ${formatKm(paraEncerrar.kmInicial)}. A quilometragem percorrida é calculada pela diferença, e o odômetro do veículo é atualizado quando o km final for maior que o atual.`}
      textoConfirmar="Encerrar"
      textoPendente="Encerrando…"
      pending={pending}
      erros={erros}
      onSubmit={onSubmit}
      onCancelar={onCancelar}
    >
      <SecaoCampos>
        <div className="field">
          <label htmlFor="kmFinal">Quilometragem final</label>
          <input
            id="kmFinal"
            className="input"
            type="number"
            // Não pode ser menor que a abertura — a API recusa com 422.
            min={paraEncerrar.kmInicial}
            max={2000000}
            required
            autoFocus
            value={form.kmFinal}
            onChange={(e) => onFormChange({ ...form, kmFinal: e.target.value })}
          />
        </div>
        <div className="field">
          <label htmlFor="dataFim">Fim (opcional)</label>
          <input
            id="dataFim"
            className="input"
            type="datetime-local"
            // Não pode ser anterior ao início (RN06) nem futura (a API dá margem de
            // 1 dia por causa do fuso). Em branco, a API assume "agora".
            min={paraInputDataHora(paraEncerrar.dataInicio)}
            max={agoraInputDataHora()}
            value={form.dataFim}
            onChange={(e) => onFormChange({ ...form, dataFim: e.target.value })}
          />
        </div>
      </SecaoCampos>
    </FormDialog>
  )
}

export function RotasPage() {
  const queryClient = useQueryClient()
  const user = useSession()
  const podeCadastrar = pode.editarRotas(user?.role)
  const podeExcluir = pode.excluir(user?.role)

  const [aberto, setAberto] = useState(false)
  const [editando, setEditando] = useState<RotaResponse | null>(null)
  const [form, setForm] = useState(FORM_VAZIO)
  // Guarda a última sugestão de km para não sobrescrever um valor digitado à mão.
  // Nunca aparece na tela — só é lido/escrito dentro de handlers — então é ref, não
  // state: mudar esse valor não precisa redesenhar o componente.
  const kmSugeridoRef = useRef('')
  const [erros, setErros] = useState<string[]>([])

  const [paraEncerrar, setParaEncerrar] = useState<RotaResponse | null>(null)
  const [formEncerramento, setFormEncerramento] = useState(ENCERRAMENTO_VAZIO)
  const [errosEncerramento, setErrosEncerramento] = useState<string[]>([])

  const [paraExcluir, setParaExcluir] = useState<RotaResponse | null>(null)
  const [errosExclusao, setErrosExclusao] = useState<string[]>([])

  const [situacao, setSituacao] = useState<FiltroDeSituacao>('todas')
  const ativo = ATIVO_DO_FILTRO[situacao]
  const paginacao = usePaginacaoServidor()

  const rotasQuery = useQuery({
    queryKey: ['rotas', paginacao.pagina, paginacao.tamanhoPagina, situacao],
    queryFn: () => rotasApi.getAll({ ativo, pagina: paginacao.pagina, tamanhoPagina: paginacao.tamanhoPagina }),
  })
  const motoristasQuery = useQuery({ queryKey: ['motoristas'], queryFn: motoristasApi.getAll })
  const veiculosQuery = useQuery({ queryKey: ['veiculos'], queryFn: veiculosApi.getAll })

  const motoristas = motoristasQuery.data ?? []
  const veiculos = veiculosParaLancar(veiculosQuery.data ?? [], editando?.codigoVeiculo)
  const dados = rotasQuery.data
  const rotas = dados?.itens ?? []

  // Nome do motorista **e placa do veículo** agora vêm desnormalizados na resposta — a
  // tabela não cruza mais nada. O mapa sobreviveu só para as sugestões de quilometragem
  // (abertura e encerramento), que precisam do odômetro atual do veículo, e para isso a
  // tela já carrega a lista de veículos por causa do select do formulário.
  const veiculoPorId = useMemo(
    () => new Map((veiculosQuery.data ?? []).map((v) => [v.id, v])),
    [veiculosQuery.data],
  )

  /**
   * Troca de veículo sugere o odômetro atual dele como quilometragem de abertura,
   * exceto se o operador já digitou um km próprio.
   */
  function aplicarVeiculo(codigoVeiculo: string) {
    const veiculo = veiculoPorId.get(Number(codigoVeiculo))
    const nova = veiculo ? String(veiculo.quilometragem) : ''
    setForm((atual) => {
      const podeSubstituir = atual.kmInicial === '' || atual.kmInicial === kmSugeridoRef.current
      return {
        ...atual,
        codigoVeiculo,
        kmInicial: nova !== '' && podeSubstituir ? nova : atual.kmInicial,
      }
    })
    if (nova !== '') kmSugeridoRef.current = nova
  }

  // Cadastro e edição compartilham o mesmo formulário: o id decide o verbo HTTP.
  // Só o POST leva `kmInicial` — o PUT não altera o hodômetro de abertura.
  const salvarMutation = useMutation({
    mutationFn: ({ id, body }: { id: number | null; body: CriarRotaRequest }) =>
      id === null
        ? rotasApi.create(body)
        : rotasApi.update(id, {
            enderecoPartida: body.enderecoPartida,
            enderecoChegada: body.enderecoChegada,
            latitudePartida: body.latitudePartida,
            longitudePartida: body.longitudePartida,
            latitudeChegada: body.latitudeChegada,
            longitudeChegada: body.longitudeChegada,
            distanciaMetros: body.distanciaMetros,
            duracaoEstimadaSegundos: body.duracaoEstimadaSegundos,
            polylineCodificada: body.polylineCodificada,
            codigoMotorista: body.codigoMotorista,
            codigoVeiculo: body.codigoVeiculo,
            dataInicio: body.dataInicio,
          }),
    onSuccess: (_, { id }) => {
      fecharForm()
      queryClient.invalidateQueries({ queryKey: ['rotas'] })
      // Abrir rota com `kmInicial` acima do odômetro avança o veículo (o veículo rodou
      // fora do sistema), e o odômetro é o que define `atrasada`/`kmRestantes`.
      if (id === null) {
        queryClient.invalidateQueries({ queryKey: ['veiculos'] })
        queryClient.invalidateQueries({ queryKey: ['manutencoes'] })
      }
    },
    onError: (error) =>
      setErros(
        mensagensDeErro(
          error,
          editando ? 'Não foi possível salvar as alterações.' : 'Não foi possível cadastrar a rota.',
        ),
      ),
  })

  const encerrarMutation = useMutation({
    mutationFn: ({ id, body }: { id: number; body: EncerrarRotaRequest }) =>
      rotasApi.encerrar(id, body),
    onSuccess: () => {
      fecharEncerramento()
      queryClient.invalidateQueries({ queryKey: ['rotas'] })
      // Encerrar avança o odômetro do veículo, e é dele que dependem `atrasada` e
      // `kmRestantes` das manutenções. A cadeia é rota → veículo → manutenção.
      queryClient.invalidateQueries({ queryKey: ['veiculos'] })
      queryClient.invalidateQueries({ queryKey: ['manutencoes'] })
      // E é aqui que o `kmPercorrido` é apurado — o denominador do custo por km.
      queryClient.invalidateQueries({ queryKey: ['custos'] })
    },
    onError: (error) =>
      setErrosEncerramento(mensagensDeErro(error, 'Não foi possível encerrar a rota.')),
  })

  const excluirMutation = useMutation({
    mutationFn: (id: number) => rotasApi.remove(id),
    onSuccess: (_, id) => {
      setParaExcluir(null)
      setErrosExclusao([])
      if (editando?.id === id) fecharForm()
      queryClient.invalidateQueries({ queryKey: ['rotas'] })
      // Excluir uma rota aberta solta o veículo: a coluna "Situação" de /veiculos
      // ficaria dizendo "Em rota" até o próximo staleTime.
      queryClient.invalidateQueries({ queryKey: ['veiculos'] })
      // Se a rota estava encerrada, o `kmPercorrido` dela some do custo por km.
      queryClient.invalidateQueries({ queryKey: ['custos'] })
    },
    onError: (error) => setErrosExclusao(mensagensDeErro(error, 'Não foi possível excluir a rota.')),
  })

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    salvarMutation.mutate({
      id: editando?.id ?? null,
      body: {
        enderecoPartida: form.enderecoPartida,
        enderecoChegada: form.enderecoChegada,
        latitudePartida: form.latitudePartida,
        longitudePartida: form.longitudePartida,
        latitudeChegada: form.latitudeChegada,
        longitudeChegada: form.longitudeChegada,
        distanciaMetros: form.distanciaMetros,
        duracaoEstimadaSegundos: form.duracaoEstimadaSegundos,
        polylineCodificada: form.polylineCodificada,
        codigoMotorista: Number(form.codigoMotorista),
        codigoVeiculo: Number(form.codigoVeiculo),
        dataInicio: form.dataInicio,
        kmInicial: Number(form.kmInicial),
      },
    })
  }

  function handleEncerrar(e: FormEvent) {
    e.preventDefault()
    if (!paraEncerrar) return
    encerrarMutation.mutate({
      id: paraEncerrar.id,
      body: {
        kmFinal: Number(formEncerramento.kmFinal),
        // Em branco a API assume "agora".
        dataFim: formEncerramento.dataFim || null,
      },
    })
  }

  function abrirCadastro() {
    setEditando(null)
    setForm({ ...FORM_VAZIO, dataInicio: agoraInputDataHora() })
    kmSugeridoRef.current = ''
    setErros([])
    setAberto(true)
  }

  function abrirEdicao(rota: RotaResponse) {
    setEditando(rota)
    // `dataCalculoRota` é o discriminador do bloco de traçado: nula, os campos de
    // coordenada da resposta estão nos seus zeros — e (0,0) não é um ponto que a rota
    // tenha de fato.
    const temTracado = rota.dataCalculoRota != null
    setForm({
      enderecoPartida: rota.enderecoPartida,
      enderecoChegada: rota.enderecoChegada,
      latitudePartida: temTracado ? (rota.latitudePartida ?? null) : null,
      longitudePartida: temTracado ? (rota.longitudePartida ?? null) : null,
      latitudeChegada: temTracado ? (rota.latitudeChegada ?? null) : null,
      longitudeChegada: temTracado ? (rota.longitudeChegada ?? null) : null,
      distanciaMetros: temTracado ? rota.distanciaMetros : null,
      duracaoEstimadaSegundos: temTracado ? rota.duracaoEstimadaSegundos : null,
      polylineCodificada: temTracado ? (rota.polylineCodificada ?? null) : null,
      codigoMotorista: String(rota.codigoMotorista),
      codigoVeiculo: String(rota.codigoVeiculo),
      dataInicio: paraInputDataHora(rota.dataInicio),
      // Não vai no PUT, mas o estado precisa do campo — a edição nem o exibe.
      kmInicial: String(rota.kmInicial),
    })
    kmSugeridoRef.current = ''
    setErros([])
    setAberto(true)
  }

  function fecharForm() {
    setAberto(false)
    setEditando(null)
    setForm(FORM_VAZIO)
    kmSugeridoRef.current = ''
    setErros([])
  }

  function abrirEncerramento(rota: RotaResponse) {
    setParaEncerrar(rota)
    setFormEncerramento({
      // O odômetro atual do veículo é o palpite mais próximo do real; sem o veículo
      // em cache, o km de abertura é o mínimo aceito pela API.
      kmFinal: String(veiculoPorId.get(rota.codigoVeiculo)?.quilometragem ?? rota.kmInicial),
      dataFim: agoraInputDataHora(),
    })
    setErrosEncerramento([])
  }

  function fecharEncerramento() {
    setParaEncerrar(null)
    setFormEncerramento(ENCERRAMENTO_VAZIO)
    setErrosEncerramento([])
  }

  useAcaoDeNavegacao((acao) => {
    if (acao.tipo === 'lancar' && podeCadastrar) abrirCadastro()
  })

  const semCadastrosBase =
    (motoristasQuery.isSuccess && motoristas.length === 0) ||
    (veiculosQuery.isSuccess && veiculos.length === 0)

  const mostrarAcoes = podeCadastrar || podeExcluir
  const colunas = mostrarAcoes ? 8 : 7

  return (
    <AppLayout>
      <PageHeader
        titulo="Rotas"
        subtitulo="Rotas cadastradas e sua situação atual."
        acoes={
          podeCadastrar && (
            <button
              type="button"
              className="btn btn-primary"
              onClick={abrirCadastro}
              disabled={semCadastrosBase}
              title={semCadastrosBase ? 'Cadastre ao menos um motorista e um veículo antes.' : undefined}
            >
              Nova rota
            </button>
          )
        }
      />

      {aberto && podeCadastrar && (editando || !semCadastrosBase) && (
        <RotaFormulario
          editando={editando}
          form={form}
          onFormChange={setForm}
          onAplicarVeiculo={aplicarVeiculo}
          onSubmit={handleSubmit}
          onCancelar={fecharForm}
          pending={salvarMutation.isPending}
          erros={erros}
          motoristas={motoristas}
          veiculos={veiculos}
        />
      )}

      <Bloco
        titulo="Rotas da frota"
        acoes={
          <FiltroPilulas<FiltroDeSituacao>
            rotulo="Situação"
            valor={situacao}
            onMudar={(valor) => {
              setSituacao(valor)
              paginacao.resetar()
            }}
            opcoes={[
              { valor: 'todas', rotulo: 'Todas' },
              { valor: 'abertas', rotulo: 'Abertas' },
              { valor: 'encerradas', rotulo: 'Encerradas' },
            ]}
          />
        }
      >
        <TabelaRotas
          rotas={rotas}
          textoVazio={TEXTO_VAZIO[situacao]}
          colunas={colunas}
          mostrarAcoes={mostrarAcoes}
          podeCadastrar={podeCadastrar}
          podeExcluir={podeExcluir}
          pending={rotasQuery.isPending}
          error={rotasQuery.error}
          isSuccess={rotasQuery.isSuccess}
          onEncerrar={abrirEncerramento}
          onEditar={abrirEdicao}
          onExcluir={(rota) => {
            setErrosExclusao([])
            setParaExcluir(rota)
          }}
        />
      </Bloco>

      <Paginacao {...paginacao.props(dados)} pending={rotasQuery.isFetching} />

      {paraEncerrar && (
        <EncerramentoRotaFormulario
          paraEncerrar={paraEncerrar}
          placa={paraEncerrar.veiculoPlaca ?? `#${paraEncerrar.codigoVeiculo}`}
          form={formEncerramento}
          onFormChange={setFormEncerramento}
          onSubmit={handleEncerrar}
          onCancelar={fecharEncerramento}
          pending={encerrarMutation.isPending}
          erros={errosEncerramento}
        />
      )}

      {paraExcluir && (
        <ConfirmDialog
          titulo="Excluir rota"
          mensagem={`A rota ${paraExcluir.enderecoPartida} → ${paraExcluir.enderecoChegada} será removida junto com o histórico dela. Esta ação não pode ser desfeita.`}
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
