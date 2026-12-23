import { useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { documentosApi } from '../api/documentos'
import { mensagensDeErro } from '../api/errors'
import { motoristasApi } from '../api/motoristas'
import { veiculosApi } from '../api/veiculos'
import type { DocumentoResponse, SituacaoDoDocumento, TipoDocumento } from '../api/types'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { AppLayout, PageHeader } from '../components/AppLayout'
import { Bloco, FiltroPilulas, IdentidadeDoVeiculo } from '../components/Blocos'
import { OpcoesDeVeiculo } from '../components/OpcoesDeVeiculo'
import { ConfirmDialog, FormDialog, Paginacao, RowActions, SecaoCampos, TableStates } from '../components/Table'
import {
  donoDoDocumento,
  FAIXA_AVISO_DOCUMENTO,
  nomeDoDocumento,
  prazoDoDocumento,
  ROTULO_DO_TIPO,
  SITUACAO_DO_DOCUMENTO,
} from '../lib/documento'
import { formatDate, paraInputDate } from '../lib/format'
import { usePaginacao } from '../lib/paginacao'

const mutedText = 'var(--color-text-muted)'

type Dono = 'veiculo' | 'motorista'
type Filtro = 'Todos' | SituacaoDoDocumento

const FORM_VAZIO = {
  tipo: 'Licenciamento' as TipoDocumento,
  donoDoOutro: 'veiculo' as Dono,
  veiculoId: '',
  motoristaId: '',
  descricao: '',
  dataVencimento: '',
}

type FormDocumento = typeof FORM_VAZIO

function donoDoTipo(form: FormDocumento): Dono {
  if (form.tipo === 'Outro') return form.donoDoOutro
  return form.tipo === 'Cnh' ? 'motorista' : 'veiculo'
}

const aceitaDescricao = (tipo: TipoDocumento) => tipo === 'Outro' || tipo === 'Seguro'

function DonoDoDocumento({ form, mudar }: { form: FormDocumento; mudar: (campos: Partial<FormDocumento>) => void }) {
  const veiculosQuery = useQuery({ queryKey: ['veiculos'], queryFn: veiculosApi.getAll })
  const motoristasQuery = useQuery({ queryKey: ['motoristas'], queryFn: motoristasApi.getAll })

  return (
    <>
      <div className="field">
        <label htmlFor="tipoDocumento">Documento</label>
        <select
          id="tipoDocumento"
          className="input"
          value={form.tipo}
          onChange={(e) => mudar({ tipo: e.target.value as TipoDocumento })}
        >
          {Object.entries(ROTULO_DO_TIPO).map(([tipo, rotulo]) => (
            <option key={tipo} value={tipo}>
              {rotulo}
            </option>
          ))}
        </select>
      </div>

      {form.tipo === 'Outro' && (
        <div className="field">
          <label htmlFor="donoDocumento">Pertence a</label>
          <select
            id="donoDocumento"
            className="input"
            value={form.donoDoOutro}
            onChange={(e) => mudar({ donoDoOutro: e.target.value as Dono })}
          >
            <option value="veiculo">Um veículo</option>
            <option value="motorista">Um motorista</option>
          </select>
        </div>
      )}

      {donoDoTipo(form) === 'veiculo' ? (
        <div className="field">
          <label htmlFor="veiculoDocumento">Veículo</label>
          <select
            id="veiculoDocumento"
            className="input"
            required
            value={form.veiculoId}
            onChange={(e) => mudar({ veiculoId: e.target.value })}
          >
            <option value="">Selecione…</option>
            <OpcoesDeVeiculo veiculos={veiculosQuery.data ?? []} />
          </select>
        </div>
      ) : (
        <div className="field">
          <label htmlFor="motoristaDocumento">Motorista</label>
          <select
            id="motoristaDocumento"
            className="input"
            required
            value={form.motoristaId}
            onChange={(e) => mudar({ motoristaId: e.target.value })}
          >
            <option value="">Selecione…</option>
            {(motoristasQuery.data ?? [])
              .filter((m) => m.ativo)
              .map((m) => (
                <option key={m.id} value={m.id}>
                  {m.nome}
                </option>
              ))}
          </select>
        </div>
      )}
    </>
  )
}

function DocumentoFormulario({
  editando,
  onSalvo,
  onCancelar,
}: {
  editando: DocumentoResponse | null
  onSalvo: () => void
  onCancelar: () => void
}) {
  const [form, setForm] = useState<FormDocumento>(() =>
    editando
      ? {
          ...FORM_VAZIO,
          tipo: editando.tipo,
          descricao: editando.descricao ?? '',
          dataVencimento: paraInputDate(editando.dataVencimento),
        }
      : FORM_VAZIO,
  )
  const mudar = (campos: Partial<FormDocumento>) => setForm((atual) => ({ ...atual, ...campos }))

  const salvarMutation = useMutation({
    mutationFn: () => {
      const comum = {
        descricao: (aceitaDescricao(form.tipo) && form.descricao.trim()) || null,
        dataVencimento: form.dataVencimento,
      }
      if (editando) return documentosApi.update(editando.id, comum)

      const dono = donoDoTipo(form)
      return documentosApi.create({
        ...comum,
        tipo: form.tipo,
        veiculoId: dono === 'veiculo' ? Number(form.veiculoId) : null,
        motoristaId: dono === 'motorista' ? Number(form.motoristaId) : null,
      })
    },
    onSuccess: onSalvo,
  })

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    salvarMutation.mutate()
  }

  return (
    <FormDialog
      titulo={editando ? 'Renovar documento' : 'Novo documento'}
      descricao={
        editando
          ? `${nomeDoDocumento(editando)} de ${donoDoDocumento(editando)}. Vencimento atual: ${formatDate(editando.dataVencimento)}.`
          : undefined
      }
      textoConfirmar={editando ? 'Salvar' : 'Cadastrar'}
      textoPendente="Salvando…"
      largura={editando ? undefined : 760}
      pending={salvarMutation.isPending}
      erros={salvarMutation.error ? mensagensDeErro(salvarMutation.error, 'Não foi possível salvar o documento.') : []}
      onSubmit={handleSubmit}
      onCancelar={onCancelar}
    >
      <SecaoCampos>
        {!editando && <DonoDoDocumento form={form} mudar={mudar} />}

        {aceitaDescricao(form.tipo) && (
          <div className="field">
            <label htmlFor="descricaoDocumento">
              {form.tipo === 'Outro' ? 'Qual documento' : 'Descrição (opcional)'}
            </label>
            <input
              id="descricaoDocumento"
              className="input"
              type="text"
              maxLength={100}
              required={form.tipo === 'Outro'}
              placeholder={form.tipo === 'Outro' ? 'Ex.: aferição do tacógrafo' : 'Ex.: seguro da carga'}
              value={form.descricao}
              onChange={(e) => mudar({ descricao: e.target.value })}
            />
          </div>
        )}

        <div className="field">
          <label htmlFor="vencimentoDocumento">{editando ? 'Novo vencimento' : 'Vencimento'}</label>
          <input
            id="vencimentoDocumento"
            className="input"
            type="date"
            required
            value={form.dataVencimento}
            onChange={(e) => mudar({ dataVencimento: e.target.value })}
          />
        </div>

        {form.tipo === 'Cnh' && (
          <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
            Use a validade que está na CNH do motorista. O sistema guarda só essa data.
          </p>
        )}
      </SecaoCampos>
    </FormDialog>
  )
}

export function DocumentosPage() {
  const queryClient = useQueryClient()
  const user = useSession()
  const podeEditar = pode.editarDocumentos(user?.role)
  const podeExcluir = pode.excluir(user?.role)

  const [filtro, setFiltro] = useState<Filtro>('Todos')
  const [formulario, setFormulario] = useState<{ editando: DocumentoResponse | null } | null>(null)
  const [paraExcluir, setParaExcluir] = useState<DocumentoResponse | null>(null)

  const documentosQuery = useQuery({ queryKey: ['documentos'], queryFn: documentosApi.getAll })
  const invalidar = () => queryClient.invalidateQueries({ queryKey: ['documentos'] })

  const excluirMutation = useMutation({
    mutationFn: (id: number) => documentosApi.remove(id),
    onSuccess: () => {
      setParaExcluir(null)
      invalidar()
    },
  })

  const documentos = documentosQuery.data ?? []
  const contar = (situacao: SituacaoDoDocumento) => documentos.filter((d) => d.situacao === situacao).length
  const filtrados = filtro === 'Todos' ? documentos : documentos.filter((d) => d.situacao === filtro)
  const p = usePaginacao(filtrados)

  const mostrarAcoes = podeEditar || podeExcluir
  const quantidade = (valor: number) => (documentosQuery.isSuccess ? valor : undefined)

  return (
    <AppLayout>
      <PageHeader
        titulo="Documentos"
        subtitulo="Vencimento do licenciamento, do seguro e da CNH. Renovou? Troque a data no mesmo documento."
        acoes={
          podeEditar && (
            <button type="button" className="btn btn-primary" onClick={() => setFormulario({ editando: null })}>
              Novo documento
            </button>
          )
        }
      />

      {formulario && podeEditar && (
        <DocumentoFormulario
          editando={formulario.editando}
          onSalvo={() => {
            setFormulario(null)
            invalidar()
          }}
          onCancelar={() => setFormulario(null)}
        />
      )}

      <Bloco
        titulo="Vencimentos"
        nota={`O aviso começa ${FAIXA_AVISO_DOCUMENTO} dias antes, e o documento ainda vale no dia do vencimento. "Sem aviso" é o de veículo inativo ou de quem deixou de ser motorista.`}
        acoes={
          <FiltroPilulas<Filtro>
            rotulo="Situação"
            valor={filtro}
            onMudar={setFiltro}
            opcoes={[
              { valor: 'Todos', rotulo: 'Todos', quantidade: quantidade(documentos.length) },
              { valor: 'Vencido', rotulo: 'Vencidos', quantidade: quantidade(contar('Vencido')) },
              { valor: 'Vencendo', rotulo: 'Vencendo', quantidade: quantidade(contar('Vencendo')) },
              { valor: 'EmDia', rotulo: 'Em dia', quantidade: quantidade(contar('EmDia')) },
              { valor: 'SemAviso', rotulo: 'Sem aviso', quantidade: quantidade(contar('SemAviso')) },
            ]}
          />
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
                {mostrarAcoes && <th style={{ textAlign: 'right' }}>Ações</th>}
              </tr>
            </thead>
            <tbody>
              <TableStates
                colSpan={mostrarAcoes ? 5 : 4}
                pending={documentosQuery.isPending}
                error={documentosQuery.error}
                empty={documentosQuery.isSuccess && filtrados.length === 0}
                textoCarregando="Carregando documentos…"
                textoErro="Não foi possível carregar os documentos."
                textoVazio={
                  documentos.length === 0 ? 'Nenhum documento cadastrado ainda.' : 'Nenhum documento nesta situação.'
                }
              />
              {p.itensDaPagina.map((d) => {
                const { rotulo, classe } = SITUACAO_DO_DOCUMENTO[d.situacao]
                return (
                  <tr key={d.id}>
                    <td>
                      <div className="font-semibold">{nomeDoDocumento(d)}</div>
                      {d.tipo === 'Seguro' && d.descricao && <div style={{ color: mutedText }}>{d.descricao}</div>}
                    </td>
                    <td>
                      {d.motoristaNome ?? <IdentidadeDoVeiculo nome={d.veiculoNome} placa={d.veiculoPlaca ?? ''} />}
                    </td>
                    <td className="whitespace-nowrap">
                      {formatDate(d.dataVencimento)}
                      <div style={{ color: mutedText }}>{prazoDoDocumento(d.diasRestantes)}</div>
                    </td>
                    <td>
                      <span className={classe}>{rotulo}</span>
                    </td>
                    {mostrarAcoes && (
                      <td>
                        <div className="flex items-center justify-end gap-1">
                          {podeEditar && (
                            <button
                              type="button"
                              className="btn btn-secondary btn-p"
                              aria-label={`Renovar ${nomeDoDocumento(d)} de ${donoDoDocumento(d)}`}
                              onClick={() => setFormulario({ editando: d })}
                            >
                              Renovar
                            </button>
                          )}
                          <RowActions
                            descricao={`${nomeDoDocumento(d)} de ${donoDoDocumento(d)}`}
                            onExcluir={
                              podeExcluir
                                ? () => {
                                    excluirMutation.reset()
                                    setParaExcluir(d)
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

      <Paginacao {...p} pending={documentosQuery.isFetching} />

      {paraExcluir && (
        <ConfirmDialog
          titulo="Excluir documento"
          mensagem={`${nomeDoDocumento(paraExcluir)} de ${donoDoDocumento(paraExcluir)} deixará de ser acompanhado. Esta ação não pode ser desfeita.`}
          pending={excluirMutation.isPending}
          erros={
            excluirMutation.error ? mensagensDeErro(excluirMutation.error, 'Não foi possível excluir o documento.') : []
          }
          onConfirmar={() => excluirMutation.mutate(paraExcluir.id)}
          onCancelar={() => setParaExcluir(null)}
        />
      )}
    </AppLayout>
  )
}
