import { useState, type FormEvent, type ReactNode } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { mensagensDeErro } from '../api/errors'
import type { Role } from '../api/types'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { AppLayout, ErrorList, PageHeader } from './AppLayout'
import { ConfirmDialog, FormDialog, Paginacao, RowActions, SecaoCampos, TableStates } from './Table'
import { usePaginacao } from '../lib/paginacao'
import { formatDate } from '../lib/format'

const mutedText = 'var(--color-text-muted)'

const FORM_VAZIO = { nome: '', ativo: 'true', opcao: 'false' }

interface ItemCatalogo {
  id: number
  nome: string
  ativo: boolean
  dataInclusao: string
}

type CorpoCatalogo<K extends string> = { nome: string } & Record<K, boolean>

interface ApiCatalogo<T, K extends string> {
  getAll: () => Promise<T[]>
  create: (body: CorpoCatalogo<K>) => Promise<T>
  update: (id: number, body: CorpoCatalogo<K> & { ativo: boolean }) => Promise<T>
  remove: (id: number) => Promise<void>
}

/** Campo sim/não que só um dos catálogos tem: vira coluna na tabela e select no formulário. */
interface OpcaoCatalogo<K extends string> {
  campo: K
  rotulo: string
  ligada: string
  desligada: string
}

interface PalavrasDoItem {
  coluna: string
  novo: string
  comArtigo: string
  doItem: string
  plural: string
  ativo: string
  inativo: string
}

const PALAVRAS_DO_TIPO: PalavrasDoItem = {
  coluna: 'Tipo',
  novo: 'Novo tipo',
  comArtigo: 'o tipo',
  doItem: 'do tipo',
  plural: 'tipos',
  ativo: 'Ativo',
  inativo: 'Inativo',
}

interface CatalogoSimplesProps<T, K extends string> {
  api: ApiCatalogo<T, K>
  opcao?: OpcaoCatalogo<K>
  /** Raiz da chave de cache: cobre o catálogo completo e a lista de ativos do seletor. */
  chave: string
  /** Como a tela chama o item; sem ela, "tipo". */
  palavras?: PalavrasDoItem
  /** Chaves das telas que desnormalizam o nome do item. */
  invalidarTambem: string[]
  podeEditar: (role?: Role) => boolean
  /** Sufixo dos ids dos campos do formulário (`nome<sufixo>`, `ativo<sufixo>`). */
  idCampos: string
  titulo: string
  subtitulo: string
  tituloNovo: string
  tituloEdicao: string
  placeholder: string
  nota: ReactNode
  textoErro: string
  textoVazio: string
  tituloExclusao: string
  mensagemExclusao: (nome: string) => string
}

/**
 * Tela de catálogo nome + situação (tipos de combustível e de despesa), com uma opção sim/não
 * a mais quando o catálogo pede: cadastro e edição no mesmo modal, inativar pela linha e
 * excluir com confirmação.
 */
export function CatalogoSimples<T extends ItemCatalogo & Record<K, boolean>, K extends string = never>({
  api,
  opcao,
  chave,
  palavras = PALAVRAS_DO_TIPO,
  invalidarTambem,
  podeEditar,
  idCampos,
  titulo,
  subtitulo,
  tituloNovo,
  tituloEdicao,
  placeholder,
  nota,
  textoErro,
  textoVazio,
  tituloExclusao,
  mensagemExclusao,
}: Readonly<CatalogoSimplesProps<T, K>>) {
  const queryClient = useQueryClient()
  const user = useSession()
  const podeCadastrar = podeEditar(user?.role)
  const podeExcluir = pode.excluir(user?.role)

  const [aberto, setAberto] = useState(false)
  const [editando, setEditando] = useState<T | null>(null)
  const [form, setForm] = useState(FORM_VAZIO)
  const [erros, setErros] = useState<string[]>([])
  const [erroLinha, setErroLinha] = useState<string[]>([])
  const [paraExcluir, setParaExcluir] = useState<T | null>(null)
  const [errosExclusao, setErrosExclusao] = useState<string[]>([])

  // Sem `apenasAtivos`: o catálogo precisa listar também os inativos para reativá-los.
  const itensQuery = useQuery({
    queryKey: [chave],
    queryFn: () => api.getAll(),
  })

  function invalidar() {
    for (const queryKey of [chave, ...invalidarTambem]) {
      queryClient.invalidateQueries({ queryKey: [queryKey] })
    }
  }

  const montarCorpo = (nome: string, valorOpcao: boolean) =>
    ({ nome, ...(opcao && { [opcao.campo]: valorOpcao }) }) as CorpoCatalogo<K>

  // Cadastro e edição compartilham o mesmo formulário: o id decide o verbo HTTP.
  const salvarMutation = useMutation({
    mutationFn: (id: number | null) => {
      const corpo = montarCorpo(form.nome.trim(), form.opcao === 'true')
      return id === null ? api.create(corpo) : api.update(id, { ...corpo, ativo: form.ativo === 'true' })
    },
    onSuccess: () => {
      fecharForm()
      invalidar()
    },
    onError: (error) =>
      setErros(
        mensagensDeErro(
          error,
          editando ? 'Não foi possível salvar as alterações.' : `Não foi possível cadastrar ${palavras.comArtigo}.`,
        ),
      ),
  })

  // Atalho da linha: inativar tira o item do seletor sem apagar o histórico.
  const alternarAtivoMutation = useMutation({
    mutationFn: (item: T) =>
      api.update(item.id, {
        ...montarCorpo(item.nome, opcao ? item[opcao.campo] : false),
        ativo: !item.ativo,
      }),
    onSuccess: () => {
      setErroLinha([])
      invalidar()
    },
    onError: (error) => setErroLinha(mensagensDeErro(error, `Não foi possível alterar a situação ${palavras.doItem}.`)),
  })

  const excluirMutation = useMutation({
    mutationFn: (id: number) => api.remove(id),
    onSuccess: (_, id) => {
      setParaExcluir(null)
      setErrosExclusao([])
      if (editando?.id === id) fecharForm()
      invalidar()
    },
    // 422 aqui é o "em uso": a própria API responde pedindo para inativar.
    onError: (error) => setErrosExclusao(mensagensDeErro(error, `Não foi possível excluir ${palavras.comArtigo}.`)),
  })

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    salvarMutation.mutate(editando?.id ?? null)
  }

  function abrirCadastro() {
    setEditando(null)
    setForm(FORM_VAZIO)
    setErros([])
    setAberto(true)
  }

  function abrirEdicao(item: T) {
    setEditando(item)
    setForm({
      nome: item.nome,
      ativo: String(item.ativo),
      opcao: String(opcao ? item[opcao.campo] : false),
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

  const itens = itensQuery.data ?? []
  const p = usePaginacao(itens)
  const mostrarAcoes = podeCadastrar || podeExcluir
  const colunas = 3 + (opcao ? 1 : 0) + (mostrarAcoes ? 1 : 0)

  return (
    <AppLayout>
      <PageHeader
        titulo={titulo}
        subtitulo={subtitulo}
        acoes={
          podeCadastrar && (
            <button type="button" className="btn btn-primary" onClick={abrirCadastro}>
              {palavras.novo}
            </button>
          )
        }
      />

      {aberto && podeCadastrar && (
        <FormDialog
          titulo={editando ? tituloEdicao : tituloNovo}
          descricao={editando ? `Editando ${editando.nome}.` : undefined}
          textoConfirmar={editando ? 'Salvar alterações' : 'Cadastrar'}
          textoPendente="Salvando…"
          pending={salvarMutation.isPending}
          erros={erros}
          onSubmit={handleSubmit}
          onCancelar={fecharForm}
        >
          <SecaoCampos>
            <div className="field campo-largo">
              <label htmlFor={`nome${idCampos}`}>Nome</label>
              <input
                id={`nome${idCampos}`}
                className="input"
                type="text"
                placeholder={placeholder}
                maxLength={100}
                required
                value={form.nome}
                onChange={(e) => setForm({ ...form, nome: e.target.value })}
              />
            </div>
            {opcao && (
              <div className="field">
                <label htmlFor={`opcao${idCampos}`}>{opcao.rotulo}</label>
                <select
                  id={`opcao${idCampos}`}
                  className="input"
                  value={form.opcao}
                  onChange={(e) => setForm({ ...form, opcao: e.target.value })}
                >
                  <option value="false">{opcao.desligada}</option>
                  <option value="true">{opcao.ligada}</option>
                </select>
              </div>
            )}
            {editando && (
              <div className="field">
                <label htmlFor={`ativo${idCampos}`}>Situação</label>
                <select
                  id={`ativo${idCampos}`}
                  className="input"
                  value={form.ativo}
                  onChange={(e) => setForm({ ...form, ativo: e.target.value })}
                >
                  <option value="true">{palavras.ativo}</option>
                  <option value="false">{palavras.inativo}</option>
                </select>
              </div>
            )}
            <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
              {nota}
            </p>
          </SecaoCampos>
        </FormDialog>
      )}

      <ErrorList mensagens={erroLinha} />

      <div className="card card-solto card-rolavel">
        <table className="table">
          <thead>
            <tr>
              <th>{palavras.coluna}</th>
              {opcao && <th>{opcao.rotulo}</th>}
              <th>Situação</th>
              <th>Cadastrado em</th>
              {mostrarAcoes && <th style={{ textAlign: 'right' }}>Ações</th>}
            </tr>
          </thead>
          <tbody>
            <TableStates
              colSpan={colunas}
              pending={itensQuery.isPending}
              error={itensQuery.error}
              empty={itensQuery.isSuccess && itens.length === 0}
              textoCarregando={`Carregando ${palavras.plural}…`}
              textoErro={textoErro}
              textoVazio={textoVazio}
            />
            {p.itensDaPagina.map((item) => (
              <tr key={item.id} style={{ opacity: item.ativo ? 1 : 0.6 }}>
                <td className="font-semibold">{item.nome}</td>
                {opcao && <td>{item[opcao.campo] ? opcao.ligada : opcao.desligada}</td>}
                <td>
                  <span className={item.ativo ? 'tag tag-success' : 'tag tag-neutral'}>
                    {item.ativo ? palavras.ativo : palavras.inativo}
                  </span>
                </td>
                <td>{formatDate(item.dataInclusao)}</td>
                {mostrarAcoes && (
                  <td>
                    <div className="flex items-center justify-end gap-1">
                      {podeCadastrar && (
                        <button
                          type="button"
                          className="btn btn-secondary btn-p"
                          onClick={() => alternarAtivoMutation.mutate(item)}
                          disabled={alternarAtivoMutation.isPending}
                        >
                          {item.ativo ? 'Inativar' : 'Ativar'}
                        </button>
                      )}
                      <RowActions
                        descricao={`${palavras.comArtigo} ${item.nome}`}
                        onEditar={podeCadastrar ? () => abrirEdicao(item) : undefined}
                        onExcluir={
                          podeExcluir
                            ? () => {
                                setErrosExclusao([])
                                setParaExcluir(item)
                              }
                            : undefined
                        }
                      />
                    </div>
                  </td>
                )}
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <Paginacao {...p} pending={itensQuery.isFetching} />

      {paraExcluir && (
        <ConfirmDialog
          titulo={tituloExclusao}
          mensagem={mensagemExclusao(paraExcluir.nome)}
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
