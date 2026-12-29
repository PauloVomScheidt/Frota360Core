import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { categoriasVeiculoApi } from '../api/categoriasVeiculo'
import { veiculosApi } from '../api/veiculos'
import { mensagensDeErro } from '../api/errors'
import type { VeiculoRequest, VeiculoResponse } from '../api/types'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { AppLayout, ErrorList, PageHeader } from '../components/AppLayout'
import { Bloco, FiltroPilulas, QuantoFalta } from '../components/Blocos'
import {
  ConfirmDialog,
  FormDialog,
  Paginacao,
  RowActions,
  SecaoCampos,
  TableStates,
} from '../components/Table'
import { usePaginacao } from '../lib/paginacao'
import { useFilaDeManutencao } from '../lib/filaDeManutencao'
import { formatDate, formatKm } from '../lib/format'

const mutedText = 'var(--color-text-muted)'

/** Valor do filtro de categoria que não é um id. */
const SEM_CATEGORIA = 'sem'

const FORM_VAZIO = { nomeVeiculo: '', marcaVeiculo: '', placa: '', ano: '', quilometragem: '', capacidadeTanque: '', categoria: '' }

type FiltroDeSituacao = 'ativos' | 'emRota' | 'disponiveis' | 'inativos'

function situacaoDoVeiculo(v: VeiculoResponse) {
  if (!v.ativo) return { rotulo: 'Inativo', classe: 'tag tag-neutral' }
  return v.emRota ? { rotulo: 'Em rota', classe: 'tag tag-accent' } : { rotulo: 'Disponível', classe: 'tag tag-success' }
}

export function VeiculosPage() {
  const queryClient = useQueryClient()
  const user = useSession()
  const podeCadastrar = pode.editarCadastros(user?.role)
  const podeExcluir = pode.excluir(user?.role)

  const [situacao, setSituacao] = useState<FiltroDeSituacao>('ativos')
  const [categoria, setCategoria] = useState('')
  const [aberto, setAberto] = useState(false)
  const [editando, setEditando] = useState<VeiculoResponse | null>(null)
  const [form, setForm] = useState(FORM_VAZIO)
  const [erros, setErros] = useState<string[]>([])
  const [erroLinha, setErroLinha] = useState<string[]>([])
  const [paraExcluir, setParaExcluir] = useState<VeiculoResponse | null>(null)
  const [errosExclusao, setErrosExclusao] = useState<string[]>([])

  const veiculosQuery = useQuery({ queryKey: ['veiculos'], queryFn: veiculosApi.getAll })
  const categoriasQuery = useQuery({
    queryKey: ['categoriasVeiculo'],
    queryFn: () => categoriasVeiculoApi.getAll(),
    enabled: podeCadastrar,
  })
  const fila = useFilaDeManutencao()

  // Cadastro e edição compartilham o mesmo formulário: o id decide o verbo HTTP.
  const salvarMutation = useMutation({
    mutationFn: ({ veiculo, body }: { veiculo: VeiculoResponse | null; body: VeiculoRequest }) =>
      veiculo === null
        ? veiculosApi.create(body)
        : veiculosApi.update(veiculo.id, { ...body, ativo: veiculo.ativo }),
    onSuccess: () => {
      fecharForm()
      queryClient.invalidateQueries({ queryKey: ['veiculos'] })
      queryClient.invalidateQueries({ queryKey: ['rotas', 'intervalos'] })
      // A capacidade do tanque muda os avisos de cada abastecimento.
      queryClient.invalidateQueries({ queryKey: ['abastecimentos'] })
      // O odômetro editado muda `atrasada` e `kmRestantes` das manutenções do veículo.
      queryClient.invalidateQueries({ queryKey: ['manutencoes'] })
      queryClient.invalidateQueries({ queryKey: ['documentos'] })
      // `/custos` filtra pela categoria do veículo.
      queryClient.invalidateQueries({ queryKey: ['custos'] })
    },
    onError: (error) =>
      setErros(
        mensagensDeErro(
          error,
          editando ? 'Não foi possível salvar as alterações.' : 'Não foi possível cadastrar o veículo.',
        ),
      ),
  })

  const alternarAtivoMutation = useMutation({
    mutationFn: (v: VeiculoResponse) =>
      veiculosApi.update(v.id, {
        nomeVeiculo: v.nomeVeiculo,
        marcaVeiculo: v.marcaVeiculo,
        placa: v.placa,
        quilometragem: v.quilometragem,
        ultimoMotorista: v.ultimoMotorista ?? null,
        dataUltimaViagem: v.dataUltimaViagem ?? null,
        ano: v.ano ?? null,
        capacidadeTanque: v.capacidadeTanque ?? null,
        categoriaVeiculoId: v.categoriaVeiculoId ?? null,
        ativo: !v.ativo,
      }),
    onSuccess: () => {
      setErroLinha([])
      queryClient.invalidateQueries({ queryKey: ['veiculos'] })
      queryClient.invalidateQueries({ queryKey: ['rotas', 'intervalos'] })
      // As pendentes do veículo inativo saem da fila, e voltam com ele.
      queryClient.invalidateQueries({ queryKey: ['manutencoes'] })
      queryClient.invalidateQueries({ queryKey: ['documentos'] })
    },
    onError: (error) => setErroLinha(mensagensDeErro(error, 'Não foi possível alterar a situação do veículo.')),
  })

  const excluirMutation = useMutation({
    mutationFn: (id: number) => veiculosApi.remove(id),
    onSuccess: (_, id) => {
      setParaExcluir(null)
      setErrosExclusao([])
      if (editando?.id === id) fecharForm()
      queryClient.invalidateQueries({ queryKey: ['veiculos'] })
      queryClient.invalidateQueries({ queryKey: ['rotas', 'intervalos'] })
      queryClient.invalidateQueries({ queryKey: ['manutencoes'] })
      queryClient.invalidateQueries({ queryKey: ['documentos'] })
      // A lista de rotas mostra a placa do veículo.
      queryClient.invalidateQueries({ queryKey: ['rotas'] })
    },
    onError: (error) => setErrosExclusao(mensagensDeErro(error, 'Não foi possível excluir o veículo.')),
  })

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    salvarMutation.mutate({
      veiculo: editando,
      body: {
        nomeVeiculo: form.nomeVeiculo,
        marcaVeiculo: form.marcaVeiculo,
        placa: form.placa,
        quilometragem: Number(form.quilometragem) || 0,
        // O PUT substitui o registro inteiro: sem estes dois campos, o último
        // motorista e a última viagem (preenchidos pelas rotas) seriam apagados.
        ultimoMotorista: editando?.ultimoMotorista ?? null,
        dataUltimaViagem: editando?.dataUltimaViagem ?? null,
        ano: form.ano === '' ? null : Number(form.ano),
        capacidadeTanque: form.capacidadeTanque === '' ? null : Number(form.capacidadeTanque),
        categoriaVeiculoId: form.categoria === '' ? null : Number(form.categoria),
      },
    })
  }

  function abrirCadastro() {
    setEditando(null)
    setForm(FORM_VAZIO)
    setErros([])
    setAberto(true)
  }

  function abrirEdicao(veiculo: VeiculoResponse) {
    setEditando(veiculo)
    setForm({
      nomeVeiculo: veiculo.nomeVeiculo,
      marcaVeiculo: veiculo.marcaVeiculo,
      placa: veiculo.placa,
      ano: veiculo.ano ? String(veiculo.ano) : '',
      quilometragem: String(veiculo.quilometragem),
      capacidadeTanque: veiculo.capacidadeTanque ? String(veiculo.capacidadeTanque) : '',
      categoria: veiculo.categoriaVeiculoId ? String(veiculo.categoriaVeiculoId) : '',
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

  const todos = veiculosQuery.data ?? []
  const semCategoria = todos.filter((v) => v.ativo && !v.categoriaVeiculoId).length
  // Saem da própria lista: o motorista não lê o catálogo, e categoria sem veículo não filtra nada.
  const comCategoria = todos.filter((v) => v.categoriaVeiculoId)
  const categoriasEmUso = [
    ...new Map(comCategoria.map((v) => [String(v.categoriaVeiculoId), v.categoriaNome ?? ''])),
  ].sort(([, a], [, b]) => a.localeCompare(b))
  const veiculos = todos.filter(
    (v) => categoria === '' || String(v.categoriaVeiculoId ?? SEM_CATEGORIA) === categoria,
  )
  const categoriasDoFormulario = (categoriasQuery.data ?? []).filter(
    (c) => c.ativo || c.id === editando?.categoriaVeiculoId,
  )
  const ativos = veiculos.filter((v) => v.ativo)
  const porSituacao: Record<FiltroDeSituacao, VeiculoResponse[]> = {
    ativos,
    emRota: ativos.filter((v) => v.emRota),
    disponiveis: ativos.filter((v) => !v.emRota),
    inativos: veiculos.filter((v) => !v.ativo),
  }
  const filtrados = porSituacao[situacao]
  const p = usePaginacao(filtrados)
  // A fila já vem da mais urgente para a menos: a primeira de cada veículo é a próxima dele.
  const proximaPorVeiculo = new Map(fila.itens.toReversed().map((m) => [m.veiculoId, m]))
  const contagem = (filtro: FiltroDeSituacao) => (veiculosQuery.isSuccess ? porSituacao[filtro].length : undefined)
  const podeVerDossie = pode.verDossie(user?.role)
  const mostrarAcoes = podeCadastrar || podeExcluir || podeVerDossie
  const colunas = mostrarAcoes ? 8 : 7

  return (
    <AppLayout>
      <PageHeader
        titulo="Veículos"
        subtitulo="Situação, odômetro e a próxima manutenção de cada veículo."
        acoes={
          podeCadastrar && (
            <button
              type="button"
              className="btn btn-primary"
              onClick={abrirCadastro}
            >
              Novo veículo
            </button>
          )
        }
      />

      {aberto && podeCadastrar && (
        <FormDialog
          titulo={editando ? 'Editar veículo' : 'Novo veículo'}
          descricao={editando ? `Editando ${editando.placa} — ${editando.nomeVeiculo}.` : undefined}
          textoConfirmar={editando ? 'Salvar alterações' : 'Cadastrar'}
          textoPendente="Salvando…"
          largura={760}
          pending={salvarMutation.isPending}
          erros={erros}
          onSubmit={handleSubmit}
          onCancelar={fecharForm}
        >
          <SecaoCampos titulo="Identificação">
            <div className="field">
              <label htmlFor="nomeVeiculo">Nome do veículo</label>
              <input
                id="nomeVeiculo"
                className="input"
                type="text"
                placeholder="Ex.: Caminhão Baú"
                required
                value={form.nomeVeiculo}
                onChange={(e) => setForm({ ...form, nomeVeiculo: e.target.value })}
              />
            </div>
            <div className="field">
              <label htmlFor="marcaVeiculo">Marca</label>
              <input
                id="marcaVeiculo"
                className="input"
                type="text"
                placeholder="Ex.: Volvo"
                required
                value={form.marcaVeiculo}
                onChange={(e) => setForm({ ...form, marcaVeiculo: e.target.value })}
              />
            </div>
            <div className="field">
              <label htmlFor="placa">Placa</label>
              <input
                id="placa"
                className="input"
                type="text"
                placeholder="FRT-0000"
                required
                value={form.placa}
                onChange={(e) => setForm({ ...form, placa: e.target.value.toUpperCase() })}
              />
            </div>
            <div className="field">
              <label htmlFor="ano">Ano do modelo</label>
              <input
                id="ano"
                className="input"
                type="number"
                min={1950}
                max={new Date().getFullYear() + 1}
                placeholder="Opcional"
                value={form.ano}
                onChange={(e) => setForm({ ...form, ano: e.target.value })}
              />
            </div>
            <div className="field">
              <label htmlFor="categoriaVeiculo">Categoria</label>
              <select
                id="categoriaVeiculo"
                className="input"
                value={form.categoria}
                onChange={(e) => setForm({ ...form, categoria: e.target.value })}
              >
                <option value="">Sem categoria</option>
                {categoriasDoFormulario.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.nome}
                  </option>
                ))}
              </select>
            </div>
            <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
              A categoria é opcional. Ela agrupa veículos parecidos, para comparar custo e consumo entre eles.
            </p>
          </SecaoCampos>

          <SecaoCampos titulo="Odômetro e tanque">
            <div className="field">
              <label htmlFor="quilometragem">Quilometragem</label>
              <input
                id="quilometragem"
                className="input"
                type="number"
                min={0}
                placeholder="0"
                value={form.quilometragem}
                onChange={(e) => setForm({ ...form, quilometragem: e.target.value })}
              />
            </div>
            <div className="field">
              <label htmlFor="capacidadeTanque">Capacidade do tanque (L)</label>
              <input
                id="capacidadeTanque"
                className="input"
                type="number"
                min={1}
                max={2000}
                step={1}
                placeholder="Opcional"
                value={form.capacidadeTanque}
                onChange={(e) => setForm({ ...form, capacidadeTanque: e.target.value })}
              />
            </div>
            <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
              Com a capacidade informada, o sistema avisa quando um abastecimento passa do tanque. Some os tanques,
              se houver mais de um.
            </p>
            <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
              A quilometragem também avança sozinha pelos lançamentos de rota, manutenção e
              abastecimento — nenhum deles a faz retroceder.
            </p>
          </SecaoCampos>
        </FormDialog>
      )}

      <ErrorList mensagens={erroLinha} />

      {podeCadastrar && semCategoria > 0 && categoriasEmUso.length > 0 && categoria !== SEM_CATEGORIA && (
        <div className="aviso flex flex-wrap items-center justify-between gap-3">
          <span role="status">
            <strong>{semCategoria === 1 ? '1 veículo ativo' : `${semCategoria} veículos ativos`} sem categoria.</strong> Eles
            ficam de fora quando você compara veículos parecidos.
          </span>
          <button
            type="button"
            className="btn btn-secondary"
            onClick={() => {
              setCategoria(SEM_CATEGORIA)
              setSituacao('ativos')
            }}
          >
            Ver quais
          </button>
        </div>
      )}

      <Bloco
        titulo="Frota cadastrada"
        acoes={
          <div className="flex flex-wrap items-center gap-3">
            {categoriasEmUso.length > 0 && (
              <div className="field w-[230px]">
                <select
                  className="input"
                  aria-label="Filtrar por categoria"
                  value={categoria}
                  onChange={(e) => setCategoria(e.target.value)}
                >
                  <option value="">Todas as categorias</option>
                  {categoriasEmUso.map(([id, nome]) => (
                    <option key={id} value={id}>
                      {nome}
                    </option>
                  ))}
                  <option value={SEM_CATEGORIA}>Sem categoria</option>
                </select>
              </div>
            )}
            <FiltroPilulas<FiltroDeSituacao>
              rotulo="Situação"
              valor={situacao}
              onMudar={setSituacao}
              opcoes={[
                { valor: 'ativos', rotulo: 'Ativos', quantidade: contagem('ativos') },
                { valor: 'emRota', rotulo: 'Em rota', quantidade: contagem('emRota') },
                { valor: 'disponiveis', rotulo: 'Disponíveis', quantidade: contagem('disponiveis') },
                { valor: 'inativos', rotulo: 'Inativos', quantidade: contagem('inativos') },
              ]}
            />
          </div>
        }
      >
        <div className="card card-rolavel">
          <table className="table">
            <thead>
              <tr>
                <th>Veículo</th>
                <th>Placa</th>
                <th>Situação</th>
                <th>Odômetro</th>
                <th>Próxima manutenção</th>
                <th>Último motorista</th>
                <th>Cadastrado em</th>
                {mostrarAcoes && <th className="coluna-fixa" style={{ textAlign: 'right' }}>Ações</th>}
              </tr>
            </thead>
            <tbody>
              <TableStates
                colSpan={colunas}
                pending={veiculosQuery.isPending}
                error={veiculosQuery.error}
                empty={veiculosQuery.isSuccess && filtrados.length === 0}
                textoCarregando="Carregando veículos…"
                textoErro="Não foi possível carregar os veículos."
                textoVazio={
                  todos.length === 0
                    ? 'Nenhum veículo cadastrado ainda.'
                    : categoria === ''
                      ? 'Nenhum veículo nesta situação.'
                      : 'Nenhum veículo com estes filtros.'
                }
              />
              {p.itensDaPagina.map((v) => {
                const proxima = proximaPorVeiculo.get(v.id)
                const { rotulo, classe } = situacaoDoVeiculo(v)
                return (
                  <tr key={v.id} style={{ opacity: v.ativo ? 1 : 0.6 }}>
                    <td className="min-w-[165px]">
                      <div className="font-semibold">{v.nomeVeiculo}</div>
                      <div style={{ color: mutedText }}>{v.ano ? `${v.marcaVeiculo}, ${v.ano}` : v.marcaVeiculo}</div>
                      {v.categoriaNome && <div style={{ color: mutedText }}>{v.categoriaNome}</div>}
                    </td>
                    <td className="placa whitespace-nowrap">{v.placa}</td>
                    <td>
                      {/* `emRota` vem derivado da API: a lista de rotas é fechada para o
                          motorista, que enxerga esta tela — cruzar aqui daria 403 para ele. */}
                      <span className={classe}>{rotulo}</span>
                    </td>
                    <td className="whitespace-nowrap">{formatKm(v.quilometragem)}</td>
                    <td>
                      {proxima ? (
                        <QuantoFalta manutencao={proxima} intervalo={fila.intervalo(proxima)} />
                      ) : (
                        <span style={{ color: mutedText }}>
                          {v.ativo && fila.pendentesQuery.isSuccess && !fila.incompleta ? 'Nada agendado' : '—'}
                        </span>
                      )}
                    </td>
                    <td>{v.ultimoMotorista || '—'}</td>
                    <td>{formatDate(v.dataInclusao)}</td>
                    {mostrarAcoes && (
                      <td className="coluna-fixa">
                        <div className="flex items-center justify-end gap-1">
                          {podeVerDossie && (
                            <Link
                              to={`/veiculos/${v.id}/dossie`}
                              className="btn btn-secondary btn-p"
                              aria-label={`Dossiê do veículo ${v.placa}`}
                            >
                              Dossiê
                            </Link>
                          )}
                          {podeCadastrar && (
                            <button
                              type="button"
                              className="btn btn-secondary btn-p"
                              onClick={() => alternarAtivoMutation.mutate(v)}
                              disabled={alternarAtivoMutation.isPending}
                            >
                              {v.ativo ? 'Inativar' : 'Ativar'}
                            </button>
                          )}
                          <RowActions
                            descricao={`o veículo ${v.placa}`}
                            onEditar={podeCadastrar ? () => abrirEdicao(v) : undefined}
                            onExcluir={
                              podeExcluir
                                ? () => {
                                    setErrosExclusao([])
                                    setParaExcluir(v)
                                  }
                                : undefined
                            }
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
      </Bloco>

      <Paginacao {...p} pending={veiculosQuery.isFetching} />

      {paraExcluir && (
        <ConfirmDialog
          titulo="Excluir veículo"
          mensagem={`${paraExcluir.placa} — ${paraExcluir.nomeVeiculo} será removido da frota. Esta ação não pode ser desfeita.`}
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
