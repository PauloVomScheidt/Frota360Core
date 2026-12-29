import { useMemo, useState, type FormEvent } from 'react'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { abastecimentosApi } from '../api/abastecimentos'
import { tiposCombustivelApi } from '../api/tiposCombustivel'
import { postosApi } from '../api/postos'
import { motoristasApi } from '../api/motoristas'
import { rotasApi } from '../api/rotas'
import { veiculosApi } from '../api/veiculos'
import { mensagensDeErro } from '../api/errors'
import type {
  AbastecimentoAnteriorResponse,
  AbastecimentoFiltro,
  AbastecimentoResponse,
  MotoristaResponse,
  PostoResponse,
  RotaResponse,
  TipoCombustivelResponse,
  VeiculoResponse,
} from '../api/types'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { AppLayout, ErrorList, PageHeader } from '../components/AppLayout'
import { BotaoExportar } from '../components/BotaoExportar'
import { CampoMoeda } from '../components/CampoMoeda'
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
import { useRecorteDaUrl } from '../lib/conferencia'
import { useAcaoDeNavegacao } from '../lib/acaoDeNavegacao'
import { useExportacao } from '../lib/exportacao'
import { usePaginacaoServidor } from '../lib/paginacao'
import {
  formatConsumo,
  formatDate,
  formatKm,
  formatLitros,
  formatMoeda,
  hojeInputDate,
  paraInputDate,
} from '../lib/format'
import { filtroDePeriodo, intervaloDoFiltro, type FiltroDePeriodo } from '../lib/periodo'
import { valorTotalAbastecimento } from '../lib/abastecimento'
import { useValorAdiado } from '../lib/valorAdiado'
import { veiculosParaLancar } from '../lib/veiculo'

const mutedText = 'var(--color-text-muted)'

const FORM_VAZIO = {
  veiculoId: '',
  motoristaId: '',
  tipoCombustivelId: '',
  postoId: '',
  litros: '',
  valorLitro: '',
  odometro: '',
  notaFiscal: '',
  frentista: '',
  dataAbastecimento: '',
  observacao: '',
}

type FormularioAbastecimento = typeof FORM_VAZIO

/**
 * A média estimada desde o abastecimento anterior daquele veículo. Carrega a referência
 * junto de propósito: a tela nomeia a data e o odômetro dela para quem lança conseguir ver
 * que o cálculo pegou o lançamento certo — ou o errado.
 */
type ConsumoEstimado = {
  anterior: AbastecimentoAnteriorResponse
  km: number
  kmPorLitro: number
}

/**
 * Modal de cadastro/edição — extraído à parte por ser, sozinho, o maior bloco de JSX
 * da tela (as três variações de campo motorista/veículo conforme papel e estado de
 * edição). Nenhuma regra muda de lugar: cada `onFormChange` chama o mesmo `setForm`
 * que já existia aqui dentro.
 */
function AbastecimentoFormulario({
  editando,
  form,
  onFormChange,
  onSubmit,
  onCancelar,
  pending,
  erros,
  veiculosDisponiveis,
  veiculos,
  motoristas,
  combustiveis,
  postos,
  motorista,
  nomeUsuario,
  rotaAtiva,
  valorTotal,
  consumoEstimado,
  avisos,
}: {
  editando: AbastecimentoResponse | null
  form: FormularioAbastecimento
  onFormChange: (form: FormularioAbastecimento) => void
  onSubmit: (e: FormEvent) => void
  onCancelar: () => void
  pending: boolean
  erros: string[]
  veiculosDisponiveis: VeiculoResponse[]
  veiculos: VeiculoResponse[]
  motoristas: MotoristaResponse[]
  combustiveis: TipoCombustivelResponse[]
  postos: PostoResponse[]
  motorista: boolean
  nomeUsuario: string
  rotaAtiva: RotaResponse | null
  /** Derivado de litros × valor do litro; o servidor recalcula e ignora o que chegar. */
  valorTotal: number
  /** Nulo quando não há abastecimento anterior daquele veículo abaixo do odômetro digitado. */
  consumoEstimado: ConsumoEstimado | null
  /** O que o servidor sugere conferir antes de salvar (RN29). Nunca bloqueia. */
  avisos: string[]
}) {
  /**
   * Odômetro abaixo da ficha do veículo é **aceito** — pode ser lançamento retroativo, e o
   * servidor apenas não retrocede a quilometragem. Mas é também a cara de um erro de
   * digitação, e um número furado aqui envenena o km/l daquele veículo depois. O aviso pega
   * o dedo errado enquanto quem lança ainda sabe a verdade, sem bloquear o caso legítimo.
   */
  const quilometragemDaFicha = useMemo(() => {
    const veiculo = veiculos.find((v) => v.id === Number(form.veiculoId))
    const odometro = Number(form.odometro)

    if (!veiculo || form.odometro === '' || !Number.isFinite(odometro)) return null

    return odometro < veiculo.quilometragem ? veiculo.quilometragem : null
  }, [veiculos, form.veiculoId, form.odometro])

  return (
    <FormDialog
      titulo={editando ? 'Corrigir abastecimento' : 'Novo abastecimento'}
      descricao={
        editando
          ? `Corrigindo o abastecimento do veículo ${editando.veiculoPlaca} de ${formatDate(editando.dataAbastecimento)}. Veículo e motorista não podem ser trocados — para isso, exclua e lance de novo.`
          : undefined
      }
      textoConfirmar={editando ? 'Salvar correção' : 'Lançar'}
      textoPendente="Salvando…"
      largura={760}
      pending={pending}
      erros={erros}
      onSubmit={onSubmit}
      onCancelar={onCancelar}
    >
      {/* Veículo e motorista só existem no cadastro: trocá-los reatribuiria o gasto. */}
      {!editando && (
        <SecaoCampos titulo="Veículo e motorista">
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
              {veiculosDisponiveis.map((v) => (
                <option key={v.id} value={v.id}>
                  {v.placa} — {v.nomeVeiculo}
                </option>
              ))}
            </select>
          </div>

          {/* O motorista lança sempre em si mesmo — o campo existe para ele ver de quem é
              o gasto, não para escolher. Quem escolhe é a gestão. */}
          {motorista ? (
            <div className="field">
              <label htmlFor="motoristaId">Motorista</label>
              <input id="motoristaId" className="input" disabled value={nomeUsuario} />
            </div>
          ) : (
            <div className="field">
              <label htmlFor="motoristaId">Motorista</label>
              <select
                id="motoristaId"
                className="input"
                required
                value={form.motoristaId}
                onChange={(e) => onFormChange({ ...form, motoristaId: e.target.value })}
              >
                <option value="">Selecione…</option>
                {motoristas.map((m) => (
                  <option key={m.id} value={m.id}>
                    {m.nome}
                  </option>
                ))}
              </select>
            </div>
          )}

          {motorista && rotaAtiva && (
            <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
              Você está em rota com{' '}
              <strong style={{ color: 'var(--color-text)' }}>
                {veiculos.find((v) => v.id === rotaAtiva.codigoVeiculo)?.placa ??
                  'o veículo da rota'}
              </strong>{' '}
              ({rotaAtiva.enderecoPartida} → {rotaAtiva.enderecoChegada}) — o lançamento vai para esse veículo e
              fica vinculado à viagem.
            </p>
          )}
        </SecaoCampos>
      )}

      <SecaoCampos titulo="Abastecimento">
        <div className="field">
          <label htmlFor="tipoCombustivelId">Combustível</label>
          <select
            id="tipoCombustivelId"
            className="input"
            required
            value={form.tipoCombustivelId}
            onChange={(e) => onFormChange({ ...form, tipoCombustivelId: e.target.value })}
          >
            <option value="">Selecione…</option>
            {combustiveis.map((c) => (
              <option key={c.id} value={c.id}>
                {c.nome}
              </option>
            ))}
          </select>
        </div>

        <div className="field">
          <label htmlFor="litros">Litros</label>
          <input
            id="litros"
            type="number"
            inputMode="decimal"
            className="input"
            required
            min={0.001}
            step={0.001}
            placeholder="0,000"
            value={form.litros}
            onChange={(e) => onFormChange({ ...form, litros: e.target.value })}
          />
        </div>

        <CampoMoeda
          id="valorLitro"
          rotulo="Valor do litro (R$)"
          required
          valor={form.valorLitro}
          onChange={(valorLitro) => onFormChange({ ...form, valorLitro })}
        />

        {/* Somente leitura: o total é derivado, e quem o calcula de verdade é o servidor —
            este campo é o espelho do que ele vai gravar. */}
        <div className="field">
          <label htmlFor="valorTotal">Valor total (R$)</label>
          <input
            id="valorTotal"
            className="input"
            readOnly
            tabIndex={-1}
            style={{ background: 'var(--color-surface)' }}
            value={formatMoeda(valorTotal)}
          />
        </div>

        <div className="field">
          <label htmlFor="odometro">Odômetro (km)</label>
          <input
            id="odometro"
            type="number"
            className="input"
            required
            min={1}
            step={1}
            placeholder="0"
            value={form.odometro}
            onChange={(e) => onFormChange({ ...form, odometro: e.target.value })}
          />
        </div>

        <div className="field">
          <label htmlFor="dataAbastecimento">Data</label>
          <input
            id="dataAbastecimento"
            type="date"
            className="input"
            required
            max={hojeInputDate()}
            value={form.dataAbastecimento}
            onChange={(e) => onFormChange({ ...form, dataAbastecimento: e.target.value })}
          />
        </div>

        {quilometragemDaFicha !== null && (
          <p className="campo-largo m-0 text-sm" style={{ color: 'var(--color-warning)' }}>
            ⚠ O odômetro informado é menor que a quilometragem atual do veículo (
            <strong>{formatKm(quilometragemDaFicha)}</strong>). Confirme se o lançamento é
            retroativo — a ficha do veículo não será alterada.
          </p>
        )}

        {avisos.map((aviso) => (
          <p key={aviso} role="status" className="campo-largo m-0 text-sm" style={{ color: 'var(--color-warning)' }}>
            ⚠ {aviso}
          </p>
        ))}

        {consumoEstimado !== null && (
          <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
            Desde o abastecimento de{' '}
            <strong style={{ color: 'var(--color-text)' }}>
              {formatDate(consumoEstimado.anterior.dataAbastecimento)}
            </strong>{' '}
            ({formatKm(consumoEstimado.anterior.odometro)}): {formatKm(consumoEstimado.km)} ÷{' '}
            {formatLitros(Number(form.litros))} L ≈{' '}
            <strong style={{ color: 'var(--color-text)' }}>
              {formatConsumo(consumoEstimado.kmPorLitro)}
            </strong>{' '}
            — estimativa, e só fecha se os dois tanques foram enchidos por igual.
          </p>
        )}
      </SecaoCampos>

      <SecaoCampos titulo="Dados do posto">
        <div className="field">
          <label htmlFor="postoId">Posto</label>
          <select
            id="postoId"
            className="input"
            required
            value={form.postoId}
            onChange={(e) => onFormChange({ ...form, postoId: e.target.value })}
          >
            <option value="">Selecione…</option>
            {postos.map((p) => (
              <option key={p.id} value={p.id}>
                {p.nome}
                {p.cidade ? ` — ${p.cidade}` : ''}
              </option>
            ))}
          </select>
        </div>

        <div className="field">
          <label htmlFor="notaFiscal">Nota fiscal</label>
          <input
            id="notaFiscal"
            className="input"
            required
            maxLength={30}
            value={form.notaFiscal}
            onChange={(e) => onFormChange({ ...form, notaFiscal: e.target.value })}
          />
        </div>

        <div className="field">
          <label htmlFor="frentista">Frentista</label>
          <input
            id="frentista"
            className="input"
            maxLength={100}
            placeholder="Opcional"
            value={form.frentista}
            onChange={(e) => onFormChange({ ...form, frentista: e.target.value })}
          />
        </div>
      </SecaoCampos>

      <SecaoCampos titulo="Observação">
        <div className="field campo-largo">
          <label htmlFor="observacao">Observação (opcional)</label>
          <input
            id="observacao"
            className="input"
            maxLength={500}
            value={form.observacao}
            onChange={(e) => onFormChange({ ...form, observacao: e.target.value })}
          />
        </div>
      </SecaoCampos>
    </FormDialog>
  )
}

const PERIODO_INICIAL = filtroDePeriodo('30dias')

function FaixaAConferir({
  quantidade,
  filtrando,
  onAlternar,
}: {
  quantidade: number
  filtrando: boolean
  onAlternar: () => void
}) {
  if (quantidade === 0 && !filtrando) return null

  const contagem = `${quantidade} ${quantidade === 1 ? 'abastecimento' : 'abastecimentos'} para conferir`
  const texto =
    quantidade === 0 ? 'Nenhum abastecimento para conferir.' : filtrando ? `Mostrando só ${contagem}.` : `${contagem}.`

  return (
    <div className="aviso flex flex-wrap items-center justify-between gap-3">
      <span role="status">
        <strong>{texto}</strong>
        {!filtrando && ' Os litros, o odômetro ou o consumo fogem do habitual.'}
      </span>
      <button type="button" className="btn btn-secondary" onClick={onAlternar}>
        {filtrando ? 'Ver todos' : 'Ver quais'}
      </button>
    </div>
  )
}

/** Barra de filtros — veículo, motorista (fora do motorista) e período. */
function FiltrosAbastecimento({
  veiculos,
  motoristas,
  motorista,
  filtroVeiculo,
  filtroMotorista,
  periodo,
  temFiltro,
  onFiltroVeiculoChange,
  onFiltroMotoristaChange,
  onPeriodoChange,
  onLimpar,
}: {
  veiculos: VeiculoResponse[]
  motoristas: MotoristaResponse[]
  motorista: boolean
  filtroVeiculo: string
  filtroMotorista: string
  periodo: FiltroDePeriodo
  temFiltro: boolean
  onFiltroVeiculoChange: (v: string) => void
  onFiltroMotoristaChange: (v: string) => void
  onPeriodoChange: (p: FiltroDePeriodo) => void
  onLimpar: () => void
}) {
  return (
    <div className="card card-solto card-filtros">
      <div className="field w-[230px]">
        <label htmlFor="filtroVeiculo">Filtrar por veículo</label>
        <select
          id="filtroVeiculo"
          className="input"
          value={filtroVeiculo}
          onChange={(e) => onFiltroVeiculoChange(e.target.value)}
        >
          <option value="">Todos os veículos</option>
          <OpcoesDeVeiculo veiculos={veiculos} />
        </select>
      </div>
      {/* A lista do motorista já vem recortada: filtrar por pessoa não faria sentido lá. */}
      {!motorista && (
        <div className="field w-[200px]">
          <label htmlFor="filtroMotorista">Filtrar por motorista</label>
          <select
            id="filtroMotorista"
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
      )}
      <FiltroPeriodo valor={periodo} onMudar={onPeriodoChange} />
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

/** Tabela + rodapé de totais — a listagem propriamente dita. */
function TabelaAbastecimentos({
  abastecimentos,
  quantidade,
  motorista,
  mostrarAcoes,
  podeLancar,
  podeExcluir,
  temFiltro,
  pending,
  error,
  isSuccess,
  total,
  onEditar,
  onExcluir,
  onVerAvisos,
}: {
  /** Só as linhas da página corrente. A contagem e o total abaixo são da lista inteira. */
  abastecimentos: AbastecimentoResponse[]
  /** Quantos lançamentos o filtro devolveu — não quantos cabem na página. */
  quantidade: number
  motorista: boolean
  mostrarAcoes: boolean
  podeLancar: boolean
  podeExcluir: boolean
  temFiltro: boolean
  pending: boolean
  error: unknown
  isSuccess: boolean
  total: number
  onEditar: (a: AbastecimentoResponse) => void
  onExcluir: (a: AbastecimentoResponse) => void
  onVerAvisos: (a: AbastecimentoResponse) => void
}) {
  return (
    <>
      <div className="card card-solto card-rolavel">
        <table className="table">
          <thead>
            <tr>
              <th>Data</th>
              <th>Veículo</th>
              <th>Motorista</th>
              {!motorista && <th>Quem lançou</th>}
              <th>Combustível</th>
              <th>Posto</th>
              <th>Abastecido</th>
              <th>Valor</th>
              {mostrarAcoes && <th className="coluna-fixa" style={{ width: 90 }}>Ações</th>}
            </tr>
          </thead>
          <tbody>
            <TableStates
              colSpan={(motorista ? 7 : 8) + (mostrarAcoes ? 1 : 0)}
              pending={pending}
              error={error}
              empty={isSuccess && quantidade === 0}
              textoCarregando="Carregando abastecimentos…"
              textoErro="Não foi possível carregar os abastecimentos."
              textoVazio={
                temFiltro
                  ? 'Nenhum abastecimento encontrado com esses filtros.'
                  : 'Nenhum abastecimento nos últimos 30 dias. Para ver antes disso, mude o período.'
              }
            />
            {abastecimentos.map((a) => (
              <tr key={a.id}>
                <td style={{ whiteSpace: 'nowrap' }}>{formatDate(a.dataAbastecimento)}</td>
                <td className="min-w-[165px]">
                  <div className="placa">{a.veiculoPlaca}</div>
                  <div className="line-clamp-2 text-sm" style={{ color: mutedText }} title={a.rotaDescricao ?? undefined}>
                    {a.rotaDescricao ?? a.veiculoNome}
                  </div>
                </td>
                <td>{a.motoristaNome}</td>
                {!motorista && <td>{a.usuarioNome}</td>}
                <td>{a.tipoCombustivelNome}</td>
                <td>
                  <div>{a.postoNome}</div>
                  <div className="text-sm" style={{ color: mutedText }}>
                    NF {a.notaFiscal}
                  </div>
                </td>
                {/* Litros e preço na mesma célula: são um dado só, e a tabela já é larga. */}
                <td style={{ whiteSpace: 'nowrap' }}>
                  <div>{formatLitros(a.litros)} L</div>
                  <div className="text-sm" style={{ color: mutedText }}>
                    {formatMoeda(a.valorLitro)}/L · {a.odometro.toLocaleString('pt-BR')} km
                  </div>
                  {a.avisos.length > 0 && (
                    <button
                      type="button"
                      className={`${a.conferidoEm ? 'tag tag-neutral' : 'tag tag-warning'} mt-1 cursor-pointer`}
                      onClick={() => onVerAvisos(a)}
                      aria-label={`Ver o que conferir no abastecimento do veículo ${a.veiculoPlaca} de ${formatDate(a.dataAbastecimento)}`}
                    >
                      {a.conferidoEm ? 'Conferido' : 'Confira'}
                    </button>
                  )}
                </td>
                <td>
                  <div className="font-semibold whitespace-nowrap">{formatMoeda(a.valor)}</div>
                  {a.observacao && (
                    <div className="line-clamp-2 text-sm" style={{ color: mutedText }} title={a.observacao}>
                      {a.observacao}
                    </div>
                  )}
                </td>
                {mostrarAcoes && (
                  <td className="coluna-fixa">
                    <RowActions
                      // A lista do motorista já vem recortada pelo servidor: toda linha
                      // que ele enxerga é dele, então não há o que esconder aqui.
                      onEditar={podeLancar ? () => onEditar(a) : undefined}
                      onExcluir={podeExcluir ? () => onExcluir(a) : undefined}
                      descricao={`o abastecimento do veículo ${a.veiculoPlaca} de ${formatDate(a.dataAbastecimento)}`}
                    />
                  </td>
                )}
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {/* ⚠️ Contagem e total são do filtro inteiro, não da página: virar de página não
          pode mexer no que a tela diz que foi gasto. */}
      {quantidade > 0 && (
        <div
          className="flex flex-wrap items-center gap-6"
          style={{ color: mutedText }}
        >
          <span>
            <strong style={{ color: 'var(--color-text)' }}>{quantidade}</strong>{' '}
            {quantidade === 1 ? 'lançamento' : 'lançamentos'}
          </span>
          <span>
            Total: <strong style={{ color: 'var(--color-text)' }}>{formatMoeda(total)}</strong>
          </span>
        </div>
      )}
    </>
  )
}

export function AbastecimentosPage() {
  const queryClient = useQueryClient()
  const user = useSession()
  const podeLancar = pode.lancarAbastecimento(user?.role)
  const podeExcluir = pode.excluir(user?.role)
  const motorista = pode.verMinhasRotas(user?.role)

  const daUrl = useRecorteDaUrl(PERIODO_INICIAL)
  const [filtroVeiculo, setFiltroVeiculo] = useState(daUrl.veiculo)
  const [filtroMotorista, setFiltroMotorista] = useState('')
  const [periodo, setPeriodo] = useState<FiltroDePeriodo>(daUrl.periodo)

  const [aConferir, setAConferir] = useState(daUrl.aConferir && !motorista)

  const [aberto, setAberto] = useState(false)
  const [editando, setEditando] = useState<AbastecimentoResponse | null>(null)
  const [form, setForm] = useState(FORM_VAZIO)
  const [erros, setErros] = useState<string[]>([])

  const [paraExcluir, setParaExcluir] = useState<AbastecimentoResponse | null>(null)
  const [errosExclusao, setErrosExclusao] = useState<string[]>([])
  const [paraConferir, setParaConferir] = useState<AbastecimentoResponse | null>(null)

  // O período vira `de`/`ate` aqui: a API não conhece "últimos 7 dias".
  const { de, ate } = intervaloDoFiltro(periodo)
  const noPeriodoInicial = periodo.periodo === PERIODO_INICIAL.periodo

  const paginacao = usePaginacaoServidor()

  /** O recorte da tela, sem paginação — é ele que o resumo do rodapé também usa. */
  const recorte: AbastecimentoFiltro = {
    veiculoId: filtroVeiculo === '' ? undefined : Number(filtroVeiculo),
    motoristaId: filtroMotorista === '' ? undefined : Number(filtroMotorista),
    de,
    ate,
    aConferir: aConferir || undefined,
  }

  const filtro: AbastecimentoFiltro = {
    ...recorte,
    pagina: paginacao.pagina,
    tamanhoPagina: paginacao.tamanhoPagina,
  }

  const temFiltroNaBarra = filtroVeiculo !== '' || filtroMotorista !== '' || !noPeriodoInicial
  const temFiltro = temFiltroNaBarra || aConferir

  const abastecimentosQuery = useQuery({
    queryKey: ['abastecimentos', filtro],
    queryFn: () => abastecimentosApi.getAll(filtro),
  })

  /**
   * O rodapé "N lançamentos · Total: R$ X" vem do servidor, somando o **filtro inteiro**.
   * Somar a página diria um número diferente a cada virada — e é justamente por isso que o
   * endpoint existe. A chave carrega só o `recorte`: mudar de página não a invalida.
   */
  const resumoQuery = useQuery({
    queryKey: ['abastecimentos', 'resumo', recorte],
    queryFn: () => abastecimentosApi.resumo(recorte),
  })
  // No período inicial a faixa conta a frota toda: uma pendência antiga não pode sumir só porque
  // a tela abre nos últimos 30 dias.
  const recorteAConferir = {
    ...recorte,
    ...(noPeriodoInicial && { de: undefined, ate: undefined }),
    aConferir: true,
  }
  const aConferirQuery = useQuery({
    queryKey: ['abastecimentos', 'resumo', recorteAConferir],
    queryFn: () => abastecimentosApi.resumo(recorteAConferir),
    enabled: !motorista,
    placeholderData: keepPreviousData,
  })
  const exportacao = useExportacao(() => abastecimentosApi.exportar(recorte))
  const veiculosQuery = useQuery({ queryKey: ['veiculos'], queryFn: veiculosApi.getAll })

  // `GET /motorista` é restrito à gestão: pedir a lista como motorista devolveria 403.
  const motoristasQuery = useQuery({
    queryKey: ['motoristas'],
    queryFn: motoristasApi.getAll,
    enabled: !motorista,
  })

  // O motorista lança no carro da rota aberta, quando tem uma. É a mesma derivação de
  // MinhasRotasPage — "ativa" não é um endpoint, é `ativo` na lista dele.
  // Uma linha, não o histórico inteiro: `ativo=true` com página de 1 é o que substituiu o
  // `find(r => r.ativo)` sobre a lista completa, que a paginação do servidor inviabilizou.
  const minhasRotasQuery = useQuery({
    queryKey: ['rotas', 'minhas', 'ativa'],
    queryFn: () => rotasApi.getMinhas({ ativo: true, pagina: 1, tamanhoPagina: 1 }),
    enabled: motorista,
  })

  // Os dois catálogos alimentam o formulário e a API os abre a todos os papéis — sem
  // `enabled`, ao contrário de `['motoristas']`. `apenasAtivos`: item aposentado continua
  // nomeando o passado mas não recebe lançamento novo.
  const combustiveisQuery = useQuery({
    queryKey: ['tiposCombustivel', 'ativos'],
    queryFn: () => tiposCombustivelApi.getAll(true),
  })

  const postosQuery = useQuery({
    queryKey: ['postos', 'ativos'],
    queryFn: () => postosApi.getAll(true),
  })

  /**
   * A referência da estimativa de km/l — o abastecimento de maior odômetro abaixo do
   * digitado, naquele veículo. Antes a tela baixava o histórico inteiro e procurava no
   * cliente; agora é uma consulta de uma linha, e o servidor enxerga o histórico do veículo
   * (não o do motorista logado), o que corrige o número inflado que a role Motorista via.
   *
   * A chave começa com `['abastecimentos']`, então o `invalidar()` já a alcança.
   */
  const anteriorQuery = useQuery({
    queryKey: ['abastecimentos', 'anterior', Number(form.veiculoId), Number(form.odometro), editando?.id ?? null],
    queryFn: () =>
      abastecimentosApi.anterior(Number(form.veiculoId), Number(form.odometro), editando?.id),
    enabled: aberto && form.veiculoId !== '' && Number(form.odometro) > 0,
  })

  const rascunho = useMemo(
    () => ({
      veiculoId: Number(form.veiculoId),
      odometro: Number(form.odometro),
      litros: Number(form.litros),
      data: form.dataAbastecimento,
      ignorarId: editando?.id,
    }),
    [form.veiculoId, form.odometro, form.litros, form.dataAbastecimento, editando?.id],
  )
  const rascunhoParado = useValorAdiado(rascunho)
  const rascunhoCompleto =
    rascunho.veiculoId > 0 && rascunho.odometro > 0 && rascunho.litros > 0 && rascunho.data !== ''

  const conferenciaQuery = useQuery({
    queryKey: ['abastecimentos', 'conferencia', rascunhoParado],
    queryFn: () => abastecimentosApi.conferencia(rascunhoParado),
    enabled: aberto && rascunhoCompleto && rascunho === rascunhoParado,
  })
  // Enquanto a pessoa digita, o aviso do valor anterior já não vale.
  const avisos = rascunhoCompleto && rascunho === rascunhoParado ? (conferenciaQuery.data ?? []) : []

  const dados = abastecimentosQuery.data
  const abastecimentos = dados?.itens ?? []
  const veiculos = veiculosQuery.data ?? []
  const motoristas = motoristasQuery.data ?? []
  const combustiveis = combustiveisQuery.data ?? []
  const postos = postosQuery.data ?? []
  const rotaAtiva = (minhasRotasQuery.data?.itens ?? [])[0] ?? null

  // Com rota aberta o veículo é um só: mostrar a frota inteira seria oferecer o que o
  // servidor vai recusar com 422.
  // Memoizado sobre `*.data`, não sobre o array com fallback `?? []`, que muda de
  // identidade a cada render (mesmo cuidado do total, abaixo).
  const veiculosDisponiveis = useMemo(() => {
    const lista = veiculosParaLancar(veiculosQuery.data ?? [])
    if (!rotaAtiva) return lista
    return lista.filter((v) => v.id === rotaAtiva.codigoVeiculo)
  }, [veiculosQuery.data, rotaAtiva])

  /**
   * O abastecimento passou a mover o odômetro do veículo — é o **terceiro** caminho, ao
   * lado de abrir/encerrar rota e concluir manutenção. Por isso a cadeia inteira:
   * `atrasada`/`kmRestantes` da manutenção derivam do odômetro da ficha.
   *
   * `['custos']` continua entrando porque o valor é metade do que aquela tela soma.
   */
  function invalidar() {
    queryClient.invalidateQueries({ queryKey: ['abastecimentos'] })
    queryClient.invalidateQueries({ queryKey: ['custos'] })
    queryClient.invalidateQueries({ queryKey: ['veiculos'] })
    queryClient.invalidateQueries({ queryKey: ['rotas', 'intervalos'] })
    queryClient.invalidateQueries({ queryKey: ['manutencoes'] })
  }

  /**
   * Consumo desde o abastecimento anterior daquele veículo, no método tanque a tanque: os
   * litros que estão sendo colocados agora são os que repuseram o trecho percorrido.
   *
   * Quem escolhe a referência é o servidor (maior odômetro abaixo do digitado, ignorando o
   * próprio registro em modo de correção); aqui só se faz a divisão. A tela continua nomeando
   * a data e o odômetro da referência, para quem lança ver que a conta pegou o lançamento
   * certo — ou o errado.
   */
  const consumoEstimado = useMemo<ConsumoEstimado | null>(() => {
    const anterior = anteriorQuery.data
    const odometro = Number(form.odometro)
    const litros = Number(form.litros)

    if (!anterior || !Number.isFinite(odometro) || !Number.isFinite(litros) || litros <= 0) return null

    const km = odometro - anterior.odometro
    if (km <= 0) return null

    return { anterior, km, kmPorLitro: km / litros }
  }, [anteriorQuery.data, form.odometro, form.litros])

  /**
   * O total é derivado, e o campo da tela é só um espelho: o corpo não o carrega e o
   * servidor o recalcula. Memoizado sobre os dois campos que o compõem.
   */
  const valorTotal = useMemo(() => {
    const litros = Number(form.litros)
    const preco = Number(form.valorLitro)
    if (!Number.isFinite(litros) || !Number.isFinite(preco)) return 0
    return valorTotalAbastecimento(litros, preco)
  }, [form.litros, form.valorLitro])

  const salvarMutation = useMutation({
    mutationFn: () => {
      // `valor` fica de fora de propósito — quem o calcula é a API.
      const corpo = {
        tipoCombustivelId: Number(form.tipoCombustivelId),
        postoId: Number(form.postoId),
        litros: Number(form.litros),
        valorLitro: Number(form.valorLitro),
        odometro: Number(form.odometro),
        notaFiscal: form.notaFiscal.trim(),
        frentista: form.frentista.trim() === '' ? null : form.frentista.trim(),
        dataAbastecimento: form.dataAbastecimento,
        observacao: form.observacao === '' ? null : form.observacao,
      }

      if (editando) return abastecimentosApi.update(editando.id, corpo)

      return abastecimentosApi.create({
        ...corpo,
        veiculoId: Number(form.veiculoId),
        // O motorista não manda o campo: a API o resolve pelo token.
        motoristaId: motorista ? undefined : Number(form.motoristaId),
      })
    },
    onSuccess: () => {
      setErros([])
      fecharForm()
      invalidar()
    },
    onError: (error) =>
      setErros(mensagensDeErro(error, 'Não foi possível salvar o abastecimento.')),
  })

  const excluirMutation = useMutation({
    mutationFn: (id: number) => abastecimentosApi.remove(id),
    onSuccess: () => {
      setParaExcluir(null)
      setErrosExclusao([])
      invalidar()
    },
    onError: (error) =>
      setErrosExclusao(mensagensDeErro(error, 'Não foi possível excluir o abastecimento.')),
  })

  const conferirMutation = useMutation({
    mutationFn: (id: number) => abastecimentosApi.conferir(id),
    onSuccess: () => {
      setParaConferir(null)
      queryClient.invalidateQueries({ queryKey: ['abastecimentos'] })
    },
  })

  function fecharConferencia() {
    setParaConferir(null)
    conferirMutation.reset()
  }

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    salvarMutation.mutate()
  }

  function abrirCadastro() {
    setEditando(null)
    setForm({
      ...FORM_VAZIO,
      dataAbastecimento: hojeInputDate(),
      // Em rota aberta o carro já está decidido — um clique a menos no posto.
      veiculoId: rotaAtiva ? String(rotaAtiva.codigoVeiculo) : '',
    })
    setErros([])
    setAberto(true)
  }

  function abrirEdicao(a: AbastecimentoResponse) {
    setEditando(a)
    setForm({
      veiculoId: String(a.veiculoId),
      motoristaId: String(a.motoristaId),
      tipoCombustivelId: String(a.tipoCombustivelId),
      postoId: String(a.postoId),
      litros: String(a.litros),
      valorLitro: String(a.valorLitro),
      odometro: String(a.odometro),
      notaFiscal: a.notaFiscal,
      frentista: a.frentista ?? '',
      dataAbastecimento: paraInputDate(a.dataAbastecimento),
      observacao: a.observacao ?? '',
    })
    setErros([])
    setAberto(true)
  }

  function fecharForm() {
    setAberto(false)
    setEditando(null)
    setForm(FORM_VAZIO)
  }

  useAcaoDeNavegacao((acao) => {
    if (acao.tipo === 'lancar' && podeLancar) abrirCadastro()
  })

  const semVeiculos = veiculosQuery.isSuccess && !veiculos.some((v) => v.ativo)
  const semMotoristas = !motorista && motoristasQuery.isSuccess && motoristas.length === 0
  // Combustível e posto são obrigatórios: sem catálogo, o formulário não fecha.
  const semCombustiveis = combustiveisQuery.isSuccess && combustiveis.length === 0
  const semPostos = postosQuery.isSuccess && postos.length === 0
  const naoPodeAbrir = semVeiculos || semMotoristas || semCombustiveis || semPostos
  const mostrarAcoes = podeLancar || podeExcluir

  // ⚠️ Contagem e total do **filtro inteiro**, vindos do servidor. Somar `abastecimentos`
  // (a página) faria os dois números mudarem a cada virada de página.
  const resumo = resumoQuery.data

  return (
    <AppLayout>
      <PageHeader
        titulo="Abastecimentos"
        subtitulo={
          motorista
            ? 'Seus abastecimentos. Registre o que abasteceu, onde e por quanto — o total sai de litros × valor do litro.'
            : 'Combustível da frota. Cada lançamento fica atribuído a um motorista e a um posto credenciado, para o gasto por pessoa, veículo, posto e período.'
        }
        acoes={
          <>
            {!motorista && <BotaoExportar exportacao={exportacao} />}
            {podeLancar && (
              <button
                type="button"
                className="btn btn-primary"
                onClick={abrirCadastro}
                disabled={naoPodeAbrir}
                title={
                  semVeiculos
                    ? 'É preciso ter ao menos um veículo ativo.'
                    : semMotoristas
                      ? 'É preciso ter ao menos um motorista cadastrado.'
                      : semCombustiveis
                        ? 'É preciso ter ao menos um tipo de combustível ativo no catálogo.'
                        : semPostos
                          ? 'É preciso ter ao menos um posto credenciado.'
                          : undefined
                }
              >
                Novo abastecimento
              </button>
            )}
          </>
        }
      />

      <ErrorList mensagens={exportacao.erros} />

      {aberto && podeLancar && (editando || !naoPodeAbrir) && (
        <AbastecimentoFormulario
          editando={editando}
          form={form}
          onFormChange={setForm}
          onSubmit={handleSubmit}
          onCancelar={fecharForm}
          pending={salvarMutation.isPending}
          erros={erros}
          veiculosDisponiveis={veiculosDisponiveis}
          veiculos={veiculos}
          motoristas={motoristas}
          combustiveis={combustiveis}
          postos={postos}
          motorista={motorista}
          nomeUsuario={user?.nome ?? ''}
          rotaAtiva={rotaAtiva}
          valorTotal={valorTotal}
          consumoEstimado={consumoEstimado}
          avisos={avisos}
        />
      )}

      <FiltrosAbastecimento
        veiculos={veiculos}
        motoristas={motoristas}
        motorista={motorista}
        filtroVeiculo={filtroVeiculo}
        filtroMotorista={filtroMotorista}
        periodo={periodo}
        temFiltro={temFiltroNaBarra}
        // ⚠️ Paginação do servidor: todo filtro volta para a página 1, senão a tela abre
        // vazia ao filtrar estando na página 4 — o clamp do cliente não alcança isto.
        onFiltroVeiculoChange={(v) => {
          setFiltroVeiculo(v)
          paginacao.resetar()
        }}
        onFiltroMotoristaChange={(v) => {
          setFiltroMotorista(v)
          paginacao.resetar()
        }}
        onPeriodoChange={(p) => {
          setPeriodo(p)
          paginacao.resetar()
        }}
        onLimpar={() => {
          setAConferir(false)
          setFiltroVeiculo('')
          setFiltroMotorista('')
          setPeriodo(PERIODO_INICIAL)
          paginacao.resetar()
        }}
      />

      {aConferirQuery.data && (
        <FaixaAConferir
          quantidade={aConferirQuery.data.quantidade}
          filtrando={aConferir}
          onAlternar={() => {
            setAConferir(!aConferir)
            if (!aConferir && noPeriodoInicial) setPeriodo(filtroDePeriodo('todos'))
            if (aConferir && periodo.periodo === 'todos') setPeriodo(PERIODO_INICIAL)
            paginacao.resetar()
          }}
        />
      )}

      <TabelaAbastecimentos
        abastecimentos={abastecimentos}
        quantidade={resumo?.quantidade ?? 0}
        motorista={motorista}
        mostrarAcoes={mostrarAcoes}
        podeLancar={podeLancar}
        podeExcluir={podeExcluir}
        temFiltro={temFiltro}
        pending={abastecimentosQuery.isPending}
        error={abastecimentosQuery.error}
        isSuccess={abastecimentosQuery.isSuccess}
        total={resumo?.valorTotal ?? 0}
        onEditar={abrirEdicao}
        onExcluir={setParaExcluir}
        onVerAvisos={setParaConferir}
      />

      <Paginacao {...paginacao.props(dados)} pending={abastecimentosQuery.isFetching} />

      {paraConferir && (
        <ConfirmDialog
          titulo={`Conferir abastecimento de ${paraConferir.veiculoPlaca}`}
          mensagem={paraConferir.avisos.join('\n')}
          variante="padrao"
          textoConfirmar="Marcar como conferido"
          textoPendente="Salvando…"
          pending={conferirMutation.isPending}
          erros={
            conferirMutation.error
              ? mensagensDeErro(conferirMutation.error, 'Não foi possível marcar como conferido.')
              : []
          }
          onConfirmar={
            pode.conferirAbastecimento(user?.role) && !paraConferir.conferidoEm
              ? () => conferirMutation.mutate(paraConferir.id)
              : undefined
          }
          onCancelar={fecharConferencia}
        />
      )}

      {paraExcluir && (
        <ConfirmDialog
          titulo="Excluir abastecimento"
          mensagem={`O abastecimento de ${formatMoeda(paraExcluir.valor)} do veículo ${paraExcluir.veiculoPlaca}, lançado para ${paraExcluir.motoristaNome}, será removido.`}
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
