import { useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { tiposManutencaoApi } from '../api/tiposManutencao'
import { mensagensDeErro } from '../api/errors'
import type { TipoManutencaoResponse, TipoManutencaoUpdateRequest } from '../api/types'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { AppLayout, ErrorList, PageHeader } from '../components/AppLayout'
import {
  ConfirmDialog,
  FormDialog,
  Paginacao,
  RowActions,
  SecaoCampos,
  TableStates,
} from '../components/Table'
import { usePaginacao } from '../lib/paginacao'
import { formatDate } from '../lib/format'
import { descreverIntervalo } from '../lib/proximaManutencao'

const mutedText = 'var(--color-text-muted)'

const FORM_VAZIO = { nome: '', intervaloKm: '', intervaloMeses: '', ativo: 'true' }

export function TiposManutencaoPage() {
  const queryClient = useQueryClient()
  const user = useSession()
  const podeCadastrar = pode.editarTiposManutencao(user?.role)
  const podeExcluir = pode.excluir(user?.role)

  const [aberto, setAberto] = useState(false)
  const [editando, setEditando] = useState<TipoManutencaoResponse | null>(null)
  const [form, setForm] = useState(FORM_VAZIO)
  const [erros, setErros] = useState<string[]>([])
  const [erroLinha, setErroLinha] = useState<string[]>([])
  const [paraExcluir, setParaExcluir] = useState<TipoManutencaoResponse | null>(null)
  const [errosExclusao, setErrosExclusao] = useState<string[]>([])

  // Sem `apenasAtivos`: o catálogo precisa listar também os inativos para reativá-los.
  const tiposQuery = useQuery({
    queryKey: ['tiposManutencao'],
    queryFn: () => tiposManutencaoApi.getAll(),
  })

  // Invalida o catálogo completo e a lista de ativos (['tiposManutencao', 'ativos'])
  // usada pelo seletor de agendamento — o prefixo cobre as duas.
  function invalidarTipos() {
    queryClient.invalidateQueries({ queryKey: ['tiposManutencao'] })
  }

  // Cadastro e edição compartilham o mesmo formulário: o id decide o verbo HTTP.
  const salvarMutation = useMutation({
    mutationFn: ({ id, body }: { id: number | null; body: TipoManutencaoUpdateRequest }) =>
      id === null
        ? tiposManutencaoApi.create({ nome: body.nome, intervaloKm: body.intervaloKm, intervaloMeses: body.intervaloMeses })
        : tiposManutencaoApi.update(id, body),
    onSuccess: () => {
      fecharForm()
      invalidarTipos()
    },
    onError: (error) =>
      setErros(
        mensagensDeErro(
          error,
          editando ? 'Não foi possível salvar as alterações.' : 'Não foi possível cadastrar o tipo.',
        ),
      ),
  })

  // Atalho da linha: inativar tira o tipo do seletor sem apagar o histórico.
  const alternarAtivoMutation = useMutation({
    mutationFn: (tipo: TipoManutencaoResponse) =>
      tiposManutencaoApi.update(tipo.id, {
        nome: tipo.nome,
        intervaloKm: tipo.intervaloKm ?? null,
        intervaloMeses: tipo.intervaloMeses ?? null,
        ativo: !tipo.ativo,
      }),
    onSuccess: () => {
      setErroLinha([])
      invalidarTipos()
    },
    onError: (error) => setErroLinha(mensagensDeErro(error, 'Não foi possível alterar a situação do tipo.')),
  })

  const excluirMutation = useMutation({
    mutationFn: (id: number) => tiposManutencaoApi.remove(id),
    onSuccess: (_, id) => {
      setParaExcluir(null)
      setErrosExclusao([])
      if (editando?.id === id) fecharForm()
      invalidarTipos()
    },
    // 422 aqui é o "tipo em uso": a própria API responde pedindo para inativar.
    onError: (error) => setErrosExclusao(mensagensDeErro(error, 'Não foi possível excluir o tipo.')),
  })

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    salvarMutation.mutate({
      id: editando?.id ?? null,
      body: {
        nome: form.nome.trim(),
        // Opcional: em branco vira null, não 0 (a API exige > 0 quando informado).
        intervaloKm: form.intervaloKm === '' ? null : Number(form.intervaloKm),
        intervaloMeses: form.intervaloMeses === '' ? null : Number(form.intervaloMeses),
        ativo: form.ativo === 'true',
      },
    })
  }

  function abrirCadastro() {
    setEditando(null)
    setForm(FORM_VAZIO)
    setErros([])
    setAberto(true)
  }

  function abrirEdicao(tipo: TipoManutencaoResponse) {
    setEditando(tipo)
    setForm({
      nome: tipo.nome,
      intervaloKm: tipo.intervaloKm == null ? '' : String(tipo.intervaloKm),
      intervaloMeses: tipo.intervaloMeses == null ? '' : String(tipo.intervaloMeses),
      ativo: String(tipo.ativo),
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

  const tipos = tiposQuery.data ?? []
  const p = usePaginacao(tipos)
  const mostrarAcoes = podeCadastrar || podeExcluir
  const colunas = mostrarAcoes ? 5 : 4

  return (
    <AppLayout>
      <PageHeader
        titulo="Tipos de manutenção"
        subtitulo="Catálogo da empresa — alimenta o seletor da tela de manutenções."
        acoes={
          podeCadastrar && (
            <button
              type="button"
              className="btn btn-primary"
              onClick={abrirCadastro}
            >
              Novo tipo
            </button>
          )
        }
      />

      {aberto && podeCadastrar && (
        <FormDialog
          titulo={editando ? 'Editar tipo de manutenção' : 'Novo tipo de manutenção'}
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
              <label htmlFor="nome">Nome</label>
              <input
                id="nome"
                className="input"
                type="text"
                placeholder="Ex.: Troca de óleo"
                maxLength={100}
                required
                value={form.nome}
                onChange={(e) => setForm({ ...form, nome: e.target.value })}
              />
            </div>
            <div className="field">
              <label htmlFor="intervaloKm">Intervalo (km, opcional)</label>
              <input
                id="intervaloKm"
                className="input"
                type="number"
                min={1}
                placeholder="Ex.: 10000"
                value={form.intervaloKm}
                onChange={(e) => setForm({ ...form, intervaloKm: e.target.value })}
              />
            </div>
            <div className="field">
              <label htmlFor="intervaloMeses">Intervalo (meses, opcional)</label>
              <input
                id="intervaloMeses"
                className="input"
                type="number"
                min={1}
                max={120}
                placeholder="Ex.: 6"
                value={form.intervaloMeses}
                onChange={(e) => setForm({ ...form, intervaloMeses: e.target.value })}
              />
            </div>
            {editando && (
              <div className="field">
                <label htmlFor="ativo">Situação</label>
                <select
                  id="ativo"
                  className="input"
                  value={form.ativo}
                  onChange={(e) => setForm({ ...form, ativo: e.target.value })}
                >
                  <option value="true">Ativo</option>
                  <option value="false">Inativo</option>
                </select>
              </div>
            )}
            <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
              O nome é único por empresa. Com intervalo, o sistema sugere quilometragem e prazo ao
              agendar e, ao concluir, já propõe a próxima manutenção. Você pode ajustar ou recusar. O
              intervalo também define o que é obrigatório: um tipo só com meses, como bateria, é
              agendado pelo prazo, sem quilometragem.
            </p>
          </SecaoCampos>
        </FormDialog>
      )}

      <ErrorList mensagens={erroLinha} />

      <div className="card card-solto card-rolavel">
        <table className="table">
          <thead>
            <tr>
              <th>Tipo</th>
              <th>Intervalo</th>
              <th>Situação</th>
              <th>Cadastrado em</th>
              {mostrarAcoes && <th style={{ textAlign: 'right' }}>Ações</th>}
            </tr>
          </thead>
          <tbody>
            <TableStates
              colSpan={colunas}
              pending={tiposQuery.isPending}
              error={tiposQuery.error}
              empty={tiposQuery.isSuccess && tipos.length === 0}
              textoCarregando="Carregando tipos…"
              textoErro="Não foi possível carregar os tipos de manutenção."
              textoVazio="Nenhum tipo cadastrado ainda — cadastre o primeiro para poder agendar manutenções."
            />
            {p.itensDaPagina.map((tipo) => (
              <tr key={tipo.id} style={{ opacity: tipo.ativo ? 1 : 0.6 }}>
                <td className="font-semibold">{tipo.nome}</td>
                <td>{descreverIntervalo(tipo) ?? '—'}</td>
                <td>
                  <span className={tipo.ativo ? 'tag tag-success' : 'tag tag-neutral'}>
                    {tipo.ativo ? 'Ativo' : 'Inativo'}
                  </span>
                </td>
                <td>{formatDate(tipo.dataInclusao)}</td>
                {mostrarAcoes && (
                  <td>
                    <div className="flex items-center justify-end gap-1">
                      {podeCadastrar && (
                        <button
                          type="button"
                          className="btn btn-secondary btn-p"
                          onClick={() => alternarAtivoMutation.mutate(tipo)}
                          disabled={alternarAtivoMutation.isPending}
                        >
                          {tipo.ativo ? 'Inativar' : 'Ativar'}
                        </button>
                      )}
                      <RowActions
                        descricao={`o tipo ${tipo.nome}`}
                        onEditar={podeCadastrar ? () => abrirEdicao(tipo) : undefined}
                        onExcluir={
                          podeExcluir
                            ? () => {
                                setErrosExclusao([])
                                setParaExcluir(tipo)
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

      <Paginacao {...p} pending={tiposQuery.isFetching} />

      {paraExcluir && (
        <ConfirmDialog
          titulo="Excluir tipo de manutenção"
          mensagem={`"${paraExcluir.nome}" será removido do catálogo. Se já houver manutenções usando este tipo, a API recusa a exclusão — nesse caso, inative-o para tirá-lo do seletor sem apagar o histórico.`}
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
