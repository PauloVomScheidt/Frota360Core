import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { categoriasVeiculoApi } from '../api/categoriasVeiculo'
import { custosApi } from '../api/custos'
import { motoristasApi } from '../api/motoristas'
import { veiculosApi } from '../api/veiculos'
import type {
  CategoriaVeiculoResponse,
  CustoFiltro,
  CustoPorVeiculoResponse,
  LancamentoCustoResponse,
  MotoristaResponse,
  OrigemCusto,
  ResumoCustosResponse,
  VeiculoResponse,
} from '../api/types'
import { AppLayout, ErrorList, PageHeader } from '../components/AppLayout'
import { BotaoExportar } from '../components/BotaoExportar'
import { BarraDeComposicao, Bloco, ColunaDoResumo } from '../components/Blocos'
import { OpcoesDeVeiculo } from '../components/OpcoesDeVeiculo'
import { PainelCustoMensal } from '../components/PainelCustoMensal'
import { FiltroPeriodo, PainelDialog, Paginacao, TableStates } from '../components/Table'
import { useExportacao } from '../lib/exportacao'
import { usePaginacaoServidor } from '../lib/paginacao'
import { formatDate, formatKm, formatLitros, formatMoeda, formatMoedaInteira } from '../lib/format'
import {
  corDaVariacao,
  formatConsumo,
  formatCustoPorKm,
  formatVariacao,
  preencherMeses,
  ROTULO_ORIGEM,
  SERIES_CUSTO,
  variacaoPercentual,
} from '../lib/custo'
import {
  filtroDePeriodo,
  intervaloDoFiltro,
  mesAteHoje,
  mesmoPeriodoDoMesPassado,
  PERIODOS,
  rotuloDoTrecho,
  ultimosMeses,
  type FiltroDePeriodo,
  type Intervalo,
} from '../lib/periodo'

const mutedText = 'var(--color-text-muted)'

function FiltrosCustos({
  veiculos,
  categorias,
  motoristas,
  filtroCategoria,
  filtroVeiculo,
  filtroMotorista,
  filtroOrigem,
  periodo,
  temFiltro,
  onFiltroCategoriaChange,
  onFiltroVeiculoChange,
  onFiltroMotoristaChange,
  onFiltroOrigemChange,
  onPeriodoChange,
  onLimpar,
}: {
  veiculos: VeiculoResponse[]
  categorias: CategoriaVeiculoResponse[]
  motoristas: MotoristaResponse[]
  filtroCategoria: string
  filtroVeiculo: string
  filtroMotorista: string
  filtroOrigem: string
  periodo: FiltroDePeriodo
  temFiltro: boolean
  onFiltroCategoriaChange: (valor: string) => void
  onFiltroVeiculoChange: (valor: string) => void
  onFiltroMotoristaChange: (valor: string) => void
  onFiltroOrigemChange: (valor: string) => void
  onPeriodoChange: (valor: FiltroDePeriodo) => void
  onLimpar: () => void
}) {
  return (
    <div className="card card-solto card-filtros">
      <div className="field w-[230px]">
        <label htmlFor="filtroCategoriaCusto">Categoria</label>
        <select
          id="filtroCategoriaCusto"
          className="input"
          value={filtroCategoria}
          onChange={(e) => onFiltroCategoriaChange(e.target.value)}
        >
          <option value="">Todas as categorias</option>
          {categorias.map((c) => (
            <option key={c.id} value={c.id}>
              {c.nome}
            </option>
          ))}
        </select>
      </div>

      <div className="field w-[230px]">
        <label htmlFor="filtroVeiculoCusto">Veículo</label>
        <select
          id="filtroVeiculoCusto"
          className="input"
          value={filtroVeiculo}
          onChange={(e) => onFiltroVeiculoChange(e.target.value)}
        >
          <option value="">{filtroCategoria === '' ? 'Toda a frota' : 'Toda a categoria'}</option>
          <OpcoesDeVeiculo veiculos={veiculos} />
        </select>
      </div>

      <div className="field w-[230px]">
        <label htmlFor="filtroMotoristaCusto">Motorista</label>
        <select
          id="filtroMotoristaCusto"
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

      <div className="field w-[190px]">
        <label htmlFor="filtroOrigemCusto">Origem</label>
        <select
          id="filtroOrigemCusto"
          className="input"
          value={filtroOrigem}
          onChange={(e) => onFiltroOrigemChange(e.target.value)}
        >
          <option value="">Todas as origens</option>
          {(Object.keys(ROTULO_ORIGEM) as OrigemCusto[]).map((origem) => (
            <option key={origem} value={origem}>
              {ROTULO_ORIGEM[origem]}
            </option>
          ))}
        </select>
      </div>

      <FiltroPeriodo valor={periodo} onMudar={onPeriodoChange} id="filtroPeriodoCusto" />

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

function ResumoDosCustos({
  resumo,
  anterior,
}: {
  resumo?: ResumoCustosResponse
  /** Só nos períodos que têm um anterior equivalente ("Este mês" e "Mês passado"). */
  anterior?: { intervalo: Intervalo; resumo?: ResumoCustosResponse }
}) {
  const variacao = resumo && anterior?.resumo ? variacaoPercentual(resumo.total, anterior.resumo.total) : null
  const moeda = (valor?: number) => (valor === undefined ? '—' : formatMoeda(valor))

  return (
    <div className="bloco">
      <div className="card resumo">
        <div className="resumo-grade">
          <ColunaDoResumo
            rotulo="Custo total"
            valor={resumo ? formatMoedaInteira(resumo.total) : '—'}
            title={resumo ? formatMoeda(resumo.total) : undefined}
            itens={[
              { rotulo: 'Combustível', valor: moeda(resumo?.totalAbastecimento) },
              { rotulo: 'Manutenção', valor: moeda(resumo?.totalManutencao) },
              { rotulo: 'Despesas', valor: moeda(resumo?.totalDespesa) },
              ...(anterior
                ? [
                    {
                      rotulo: `vs. ${rotuloDoTrecho(anterior.intervalo)}`,
                      valor: variacao !== null ? formatVariacao(variacao) : anterior.resumo ? 'nada lançado' : '—',
                      cor: variacao !== null ? corDaVariacao(variacao) : undefined,
                    },
                  ]
                : []),
            ]}
          />
          {/* Este km e o da coluna ao lado são medidas diferentes: sem dizer de onde cada um
              vem, a tela pareceria se contradizer. */}
          <ColunaDoResumo
            rotulo="Custo por km"
            valor={resumo ? formatCustoPorKm(resumo.custoPorKm).replace('/km', '') : '—'}
            itens={[
              { rotulo: 'Em rotas encerradas', valor: resumo ? formatKm(resumo.kmTotal) : '—' },
              { rotulo: 'Lançamentos', valor: resumo?.quantidadeLancamentos ?? '—' },
            ]}
          />
          <ColunaDoResumo
            rotulo="Consumo médio"
            valor={resumo ? formatConsumo(resumo.consumoMedio).replace(' km/l', '') : '—'}
            unidade={resumo?.consumoMedio != null ? 'km/l' : undefined}
            itens={[
              { rotulo: 'Pelo odômetro', valor: resumo ? formatKm(resumo.kmOdometroTotal) : '—' },
              { rotulo: 'Litros considerados', valor: resumo ? formatLitros(resumo.litrosTotal) : '—' },
            ]}
          />
        </div>
      </div>
    </div>
  )
}

function TabelaPorVeiculo({
  veiculos,
  descricaoDoPeriodo,
  pending,
  error,
  onVerLancamentos,
}: {
  veiculos: CustoPorVeiculoResponse[]
  descricaoDoPeriodo: string
  pending: boolean
  error: unknown
  onVerLancamentos: (veiculo: CustoPorVeiculoResponse) => void
}) {
  const maiorTotal = Math.max(0, ...veiculos.map((v) => v.total))
  const comCustoPorKm = veiculos.filter((v) => v.custoPorKm != null)
  const maiorPorKm = comCustoPorKm.length > 1 ? Math.max(...comCustoPorKm.map((v) => v.custoPorKm ?? 0)) : null

  return (
    <Bloco
      titulo="Por veículo"
      acoes={<span className="pr-2" style={{ color: 'var(--color-text-2)' }}>{descricaoDoPeriodo}</span>}
      nota={
        veiculos.length > 0 &&
        `Clique no nome do veículo para ver os lançamentos.${maiorPorKm !== null ? ' Em vermelho, o maior custo por km.' : ''}`
      }
    >
      <div className="card card-rolavel">
        <table className="table">
          <thead>
            <tr>
              <th>Veículo</th>
              <th>Combustível</th>
              <th>Manutenção</th>
              <th>Despesas</th>
              <th>Total</th>
              <th>Km rodado</th>
              <th>Custo por km</th>
              <th>Consumo</th>
            </tr>
          </thead>
          <tbody>
            <TableStates
              colSpan={8}
              pending={pending}
              error={error}
              empty={veiculos.length === 0}
              textoCarregando="Somando custos…"
              textoErro="Não foi possível carregar o resumo."
              textoVazio="Nenhum custo lançado no período escolhido."
            />
            {veiculos.map((v) => {
              const partes = [v.totalAbastecimento, v.totalManutencao, v.totalDespesa].map((valor, i) => ({
                chave: SERIES_CUSTO[i].chave,
                cor: SERIES_CUSTO[i].cor,
                valor,
              }))
              return (
                <tr key={v.veiculoId}>
                  <td>
                    <button
                      type="button"
                      className="btn-texto"
                      aria-label={`Ver lançamentos de ${v.veiculoNome}, ${v.veiculoPlaca}`}
                      onClick={() => onVerLancamentos(v)}
                    >
                      {v.veiculoNome}
                    </button>
                    <div className="placa" style={{ color: mutedText }}>
                      {v.veiculoPlaca}
                    </div>
                  </td>
                  <td>{formatMoeda(v.totalAbastecimento)}</td>
                  <td>{formatMoeda(v.totalManutencao)}</td>
                  <td>{formatMoeda(v.totalDespesa)}</td>
                  <td className="min-w-[150px]">
                    <strong>{formatMoeda(v.total)}</strong>
                    {v.total > 0 && (
                      <div className="mt-1.5" style={{ width: `${Math.max(4, (v.total / maiorTotal) * 100)}%` }}>
                        <BarraDeComposicao altura={8} partes={partes} />
                      </div>
                    )}
                  </td>
                  <td className="whitespace-nowrap">{v.km > 0 ? formatKm(v.km) : '—'}</td>
                  <td
                    className="font-semibold whitespace-nowrap"
                    style={{
                      color: maiorPorKm !== null && v.custoPorKm === maiorPorKm ? 'var(--color-danger)' : undefined,
                    }}
                  >
                    {formatCustoPorKm(v.custoPorKm)}
                  </td>
                  <td className="whitespace-nowrap">{formatConsumo(v.consumoMedio)}</td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>
    </Bloco>
  )
}

/**
 * O período da tela não entra aqui: o gráfico é sempre de 6 meses, e um "Este mês" o
 * reduziria a uma coluna.
 */
function CustoPorMes({ filtro, descricao }: { filtro: Pick<CustoFiltro, 'veiculoId' | 'motoristaId' | 'origem'>; descricao: string }) {
  const hoje = new Date()
  const semestre = ultimosMeses(6, hoje)
  const comparacao = mesmoPeriodoDoMesPassado(hoje)
  const filtroSemestre = { ...filtro, ...semestre }
  const filtroComparacao = { ...filtro, ...comparacao }

  const semestreQuery = useQuery({
    queryKey: ['custos', 'resumo', filtroSemestre],
    queryFn: () => custosApi.resumo(filtroSemestre),
  })
  const comparacaoQuery = useQuery({
    queryKey: ['custos', 'resumo', filtroComparacao],
    queryFn: () => custosApi.resumo(filtroComparacao),
  })

  return (
    <Bloco titulo="Custo dos últimos 6 meses" acoes={<span className="pr-2" style={{ color: 'var(--color-text-2)' }}>{descricao}</span>}>
      <div className="card p-[22px]">
        {semestreQuery.isSuccess ? (
          <PainelCustoMensal
            meses={preencherMeses(semestreQuery.data.porMes, semestre)}
            comparacaoParcial={
              comparacaoQuery.data
                ? { total: comparacaoQuery.data.total, atual: mesAteHoje(hoje), anterior: comparacao }
                : undefined
            }
            atualizando={semestreQuery.isFetching}
            textoVazio="Nenhum custo nos últimos 6 meses para estes filtros."
          />
        ) : (
          <p className="m-0" style={{ color: semestreQuery.isError ? 'var(--color-danger)' : mutedText }}>
            {semestreQuery.isError ? 'Não foi possível carregar o custo por mês.' : 'Carregando custos…'}
          </p>
        )}
      </div>
    </Bloco>
  )
}

/** O período anterior com o qual faz sentido comparar o total, quando existe um. */
function periodoAnterior(filtro: FiltroDePeriodo): Intervalo | null {
  const hoje = new Date()
  if (filtro.periodo === 'esteMes') return mesmoPeriodoDoMesPassado(hoje)
  if (filtro.periodo === 'mesPassado') return mesmoPeriodoDoMesPassado(new Date(hoje.getFullYear(), hoje.getMonth(), 0))
  return null
}

function TabelaLancamentos({
  lancamentos,
  pending,
  error,
  temFiltro,
}: {
  lancamentos: LancamentoCustoResponse[]
  pending: boolean
  error: unknown
  temFiltro: boolean
}) {
  return (
    <div className="card card-rolavel">
      <table className="table">
        <thead>
          <tr>
            <th>Data</th>
            <th>Origem</th>
            <th>Veículo</th>
            <th>Motorista</th>
            <th>Categoria</th>
            <th>Valor</th>
            <th>Observação</th>
          </tr>
        </thead>
        <tbody>
          <TableStates
            colSpan={7}
            pending={pending}
            error={error}
            empty={lancamentos.length === 0}
            textoCarregando="Carregando lançamentos…"
            textoErro="Não foi possível carregar os custos."
            textoVazio={
              temFiltro
                ? 'Nenhum custo para os filtros escolhidos.'
                : 'Nenhum custo lançado ainda. Eles aparecem aqui conforme os abastecimentos e as manutenções concluídas.'
            }
          />
          {lancamentos.map((l) => (
            <tr key={`${l.origem}-${l.origemId}`}>
              <td>{formatDate(l.data)}</td>
              <td>{ROTULO_ORIGEM[l.origem]}</td>
              <td className="font-semibold">
                {l.veiculoPlaca}
                <div className="text-sm font-normal" style={{ color: mutedText }}>
                  {l.veiculoNome}
                </div>
              </td>
              <td>{l.motoristaNome ?? '—'}</td>
              <td>{l.categoria}</td>
              <td className="font-semibold">{formatMoeda(l.valor)}</td>
              <td style={{ color: mutedText }}>{l.observacao || '—'}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

/**
 * Os lançamentos de um veículo, sob demanda. Saíram da tela principal porque competiam com
 * o resumo pela atenção: quem abre `/custos` quer o total, e só desce ao lançamento quando
 * um número não fecha.
 *
 * O `recorte` que chega é o mesmo da tela (período, origem, motorista) — o modal só
 * acrescenta o veículo. Assim o que se vê aqui explica exatamente a linha que foi clicada.
 */
function LancamentosDoVeiculoDialog({
  veiculo,
  recorte,
  temFiltro,
  onFechar,
}: {
  veiculo: CustoPorVeiculoResponse
  recorte: Omit<CustoFiltro, 'pagina' | 'tamanhoPagina' | 'veiculoId'>
  temFiltro: boolean
  onFechar: () => void
}) {
  const paginacao = usePaginacaoServidor()

  const filtro: CustoFiltro = {
    ...recorte,
    veiculoId: veiculo.veiculoId,
    pagina: paginacao.pagina,
    tamanhoPagina: paginacao.tamanhoPagina,
  }

  // Mesmo prefixo `['custos']` das outras consultas — a invalidação de abastecimento,
  // manutenção, despesa e encerramento de rota já alcança este modal sem nada novo.
  const query = useQuery({
    queryKey: ['custos', filtro],
    queryFn: () => custosApi.consultar(filtro),
  })

  const dados = query.data

  return (
    <PainelDialog
      titulo={`Lançamentos — ${veiculo.veiculoPlaca}`}
      descricao={`${veiculo.veiculoNome}, com os mesmos filtros da tela.`}
      largura={920}
      rodape={`Total: ${formatMoeda(veiculo.total)}`}
      onFechar={onFechar}
    >
      <TabelaLancamentos
        lancamentos={dados?.itens ?? []}
        pending={query.isPending}
        error={query.error}
        temFiltro={temFiltro}
      />

      <Paginacao {...paginacao.props(dados)} pending={query.isFetching} />
    </PainelDialog>
  )
}

export function CustosPage() {
  /** O veículo cujo detalhe está aberto. Nulo = tela de resumo, sem modal. */
  const [lancamentosDe, setLancamentosDe] = useState<CustoPorVeiculoResponse | null>(null)
  const [filtroCategoria, setFiltroCategoria] = useState('')
  const [filtroVeiculo, setFiltroVeiculo] = useState('')
  const [filtroMotorista, setFiltroMotorista] = useState('')
  const [filtroOrigem, setFiltroOrigem] = useState('')
  // Começa no mês corrente, não em "todo o período": um total de todos os tempos não
  // responde pergunta nenhuma e ainda faz a primeira carga ser a mais cara possível.
  const [periodo, setPeriodo] = useState<FiltroDePeriodo>(filtroDePeriodo('esteMes'))

  const intervalo = intervaloDoFiltro(periodo)

  /**
   * O recorte da tela. Alimenta o resumo e é repassado ao modal de lançamentos, que só
   * acrescenta o veículo e a paginação.
   */
  const recorte = {
    categoriaVeiculoId: filtroCategoria === '' ? undefined : Number(filtroCategoria),
    veiculoId: filtroVeiculo === '' ? undefined : Number(filtroVeiculo),
    motoristaId: filtroMotorista === '' ? undefined : Number(filtroMotorista),
    origem: filtroOrigem === '' ? undefined : (filtroOrigem as OrigemCusto),
    de: intervalo.de,
    ate: intervalo.ate,
  }

  const resumoQuery = useQuery({
    queryKey: ['custos', 'resumo', recorte],
    queryFn: () => custosApi.resumo(recorte),
  })

  // A tela é de gestão, então os dois endpoints estão sempre disponíveis aqui.
  const exportacao = useExportacao(() => custosApi.exportar(recorte))
  const veiculosQuery = useQuery({ queryKey: ['veiculos'], queryFn: veiculosApi.getAll })
  const categoriasQuery = useQuery({ queryKey: ['categoriasVeiculo'], queryFn: () => categoriasVeiculoApi.getAll() })
  const motoristasQuery = useQuery({ queryKey: ['motoristas'], queryFn: motoristasApi.getAll })

  const intervaloAnterior = periodoAnterior(periodo)
  const recorteAnterior = { ...recorte, ...intervaloAnterior }
  const anteriorQuery = useQuery({
    queryKey: ['custos', 'resumo', recorteAnterior],
    queryFn: () => custosApi.resumo(recorteAnterior),
    enabled: intervaloAnterior !== null,
  })

  const resumo = resumoQuery.data
  // Com motorista ou origem no filtro, a falta de abastecimento é do recorte, não do lançamento.
  const semAbastecimento =
    filtroMotorista === '' && filtroOrigem === ''
      ? (resumo?.porVeiculo ?? []).filter((v) => v.km > 0 && v.totalAbastecimento === 0)
      : []

  const { de, ate, ...filtroDoGrafico } = recorte
  const veiculoFiltrado = (veiculosQuery.data ?? []).find((v) => v.id === recorte.veiculoId)
  const categoriaFiltrada = (categoriasQuery.data ?? []).find((c) => c.id === recorte.categoriaVeiculoId)
  const veiculosDaCategoria = (veiculosQuery.data ?? []).filter(
    (v) => filtroCategoria === '' || v.categoriaVeiculoId === recorte.categoriaVeiculoId,
  )
  const descricaoDoPeriodo =
    periodo.periodo === 'personalizado' && de && ate
      ? `${formatDate(`${de}T00:00:00`)} a ${formatDate(`${ate}T00:00:00`)}`
      : (PERIODOS.find((p) => p.valor === periodo.periodo)?.rotulo ?? '')

  const temFiltro =
    filtroCategoria !== '' ||
    filtroVeiculo !== '' ||
    filtroMotorista !== '' ||
    filtroOrigem !== '' ||
    periodo.periodo !== 'todos'

  /**
   * Mudar filtro fecha o detalhe aberto: o modal mostra o recorte da tela, e mantê-lo
   * aberto sobre um recorte que mudou embaixo dele diria uma coisa e mostraria outra.
   */
  function fecharDetalhe() {
    setLancamentosDe(null)
  }

  function limparFiltros() {
    setFiltroCategoria('')
    setFiltroVeiculo('')
    setFiltroMotorista('')
    setFiltroOrigem('')
    setPeriodo(filtroDePeriodo('todos'))
    fecharDetalhe()
  }

  return (
    <AppLayout>
      <PageHeader
        titulo="Custos"
        subtitulo="Abastecimentos, manutenções concluídas e despesas em uma visão só."
        acoes={
          <BotaoExportar exportacao={exportacao} />
        }
      />

      <ErrorList mensagens={exportacao.erros} />

      <FiltrosCustos
        veiculos={veiculosDaCategoria}
        categorias={categoriasQuery.data ?? []}
        motoristas={motoristasQuery.data ?? []}
        filtroCategoria={filtroCategoria}
        filtroVeiculo={filtroVeiculo}
        filtroMotorista={filtroMotorista}
        filtroOrigem={filtroOrigem}
        periodo={periodo}
        temFiltro={temFiltro}
        onFiltroCategoriaChange={(valor) => {
          setFiltroCategoria(valor)
          setFiltroVeiculo('')
          fecharDetalhe()
        }}
        onFiltroVeiculoChange={(valor) => {
          setFiltroVeiculo(valor)
          fecharDetalhe()
        }}
        onFiltroMotoristaChange={(valor) => {
          setFiltroMotorista(valor)
          fecharDetalhe()
        }}
        onFiltroOrigemChange={(valor) => {
          setFiltroOrigem(valor)
          fecharDetalhe()
        }}
        onPeriodoChange={(valor) => {
          setPeriodo(valor)
          fecharDetalhe()
        }}
        onLimpar={limparFiltros}
      />

      <ResumoDosCustos
        resumo={resumo}
        anterior={intervaloAnterior ? { intervalo: intervaloAnterior, resumo: anteriorQuery.data } : undefined}
      />

      {/* Os avisos existem porque, sem eles, o número da tela mente. */}
      {filtroMotorista !== '' && (
        <div className="aviso">
          <p className="m-0">Manutenção não é atribuída a motorista — este recorte mostra abastecimentos e despesas.</p>
          {/* O consumo é o que mais sofre com o recorte: o odômetro salta os abastecimentos
              dos outros motoristas, então o km cobre trechos que este não pagou. */}
          <p className="m-0">
            O consumo fica superestimado por motorista — o odômetro conta trechos abastecidos por outras pessoas.
          </p>
        </div>
      )}

      {resumo !== undefined && resumo.manutencoesSemCustoInformado > 0 && (
        <p className="aviso">
          {resumo.manutencoesSemCustoInformado}{' '}
          {resumo.manutencoesSemCustoInformado === 1
            ? 'manutenção concluída sem custo informado não entra'
            : 'manutenções concluídas sem custo informado não entram'}{' '}
          neste total.
        </p>
      )}

      {semAbastecimento.length > 0 && (
        <p className="aviso">
          {semAbastecimento.length === 1 ? 'Rodou sem abastecimento lançado: ' : 'Rodaram sem abastecimento lançado: '}
          {semAbastecimento.map((v) => `${v.veiculoPlaca} (${formatKm(v.km)})`).join(', ')}.
        </p>
      )}

      <CustoPorMes filtro={filtroDoGrafico} descricao={veiculoFiltrado?.nomeVeiculo ?? categoriaFiltrada?.nome ?? 'Toda a frota'} />

      <TabelaPorVeiculo
        veiculos={resumo?.porVeiculo ?? []}
        descricaoDoPeriodo={descricaoDoPeriodo}
        pending={resumoQuery.isPending}
        error={resumoQuery.error}
        onVerLancamentos={setLancamentosDe}
      />

      {lancamentosDe && (
        <LancamentosDoVeiculoDialog
          veiculo={lancamentosDe}
          recorte={recorte}
          temFiltro={temFiltro}
          onFechar={fecharDetalhe}
        />
      )}
    </AppLayout>
  )
}
