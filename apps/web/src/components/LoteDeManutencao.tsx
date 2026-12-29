import { useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { mensagensDeErro } from '../api/errors'
import { manutencoesApi } from '../api/manutencoes'
import type { TipoManutencaoResponse, VeiculoResponse } from '../api/types'
import { formatDate, formatKm, formatMoeda, hojeInputDate } from '../lib/format'
import {
  dividirNota,
  entraNoSelecionarTodos,
  LIMITE_DO_LOTE,
  montarLinhas,
  type EscolhaDaLinha,
  type LinhaDoLote,
  type ModoDoLote,
} from '../lib/loteDeManutencao'
import { descreverIntervalo } from '../lib/proximaManutencao'
import { kmOuNulo, vencimentoExigido } from '../lib/vencimento'
import { FiltroPilulas } from './Blocos'
import { CampoMoeda } from './CampoMoeda'
import { FormDialog, SecaoCampos, TableStates } from './Table'

const mutedText = 'var(--color-text-muted)'

function descreverVencimento(v: { quilometragemPrevista?: number | null; dataPrevista?: string | null }): string {
  return [
    v.quilometragemPrevista != null && `aos ${formatKm(v.quilometragemPrevista)}`,
    v.dataPrevista && `até ${formatDate(v.dataPrevista)}`,
  ]
    .filter(Boolean)
    .join(' ou ')
}

function LinhaDoVeiculo({
  linha,
  modo,
  kmObrigatorio,
  custo,
  mostrarCusto,
  onMudar,
}: {
  linha: LinhaDoLote
  modo: ModoDoLote
  kmObrigatorio: boolean
  custo: number | undefined
  mostrarCusto: boolean
  onMudar: (mudanca: EscolhaDaLinha) => void
}) {
  const { veiculo, ultima, pendente, marcado, proxima } = linha

  return (
    <tr>
      <td>
        <label className="flex items-center gap-2">
          <input type="checkbox" checked={marcado} onChange={(e) => onMudar({ marcado: e.target.checked })} />
          <span>
            <span className="font-semibold">{veiculo.placa}</span>
            <span className="block text-sm" style={{ color: mutedText }}>
              {veiculo.nomeVeiculo}
            </span>
          </span>
        </label>
      </td>
      <td className="whitespace-nowrap">{formatKm(veiculo.quilometragem)}</td>
      <td>
        <input
          className="input"
          style={{ width: 130 }}
          type="number"
          aria-label={`${modo === 'agendar' ? 'Km previsto' : 'Km realizado'} de ${veiculo.placa}`}
          min={1}
          max={2000000}
          required={marcado && kmObrigatorio}
          disabled={!marcado}
          value={linha.km}
          onChange={(e) => onMudar({ km: e.target.value })}
        />
      </td>
      {mostrarCusto && <td className="whitespace-nowrap tabular-nums">{custo === undefined ? '—' : formatMoeda(custo)}</td>}
      <td className="text-sm">
        {ultima ? (
          <div>
            Última aos {formatKm(ultima.quilometragemRealizada)} em {formatDate(ultima.dataRealizacao)}
          </div>
        ) : (
          <div style={{ color: mutedText }}>Sem registro anterior</div>
        )}
        {pendente && modo === 'agendar' && <div className="font-semibold">Já agendada {descreverVencimento(pendente)}</div>}
        {pendente && modo === 'feita' && (
          <label className="flex items-center gap-2">
            <input
              type="checkbox"
              checked={linha.conclui}
              disabled={!marcado}
              onChange={(e) => onMudar({ manterAgendada: !e.target.checked })}
            />
            Concluir a agendada {descreverVencimento(pendente)}
          </label>
        )}
        {marcado && proxima && (
          <div>
            Próxima{' '}
            {descreverVencimento({
              quilometragemPrevista: kmOuNulo(proxima.quilometragemPrevista),
              dataPrevista: proxima.dataPrevista,
            })}
          </div>
        )}
      </td>
    </tr>
  )
}

export function LoteDeManutencao({
  tipos,
  veiculos,
  onFechar,
}: {
  tipos: TipoManutencaoResponse[]
  veiculos: VeiculoResponse[]
  onFechar: () => void
}) {
  const queryClient = useQueryClient()
  const hoje = hojeInputDate()
  const [modo, setModo] = useState<ModoDoLote>('agendar')
  const [tipoId, setTipoId] = useState('')
  const [prazo, setPrazo] = useState('')
  const [dataRealizacao, setDataRealizacao] = useState(hoje)
  const [valorTotal, setValorTotal] = useState('')
  const [observacao, setObservacao] = useState('')
  const [querProxima, setQuerProxima] = useState(true)
  const [escolhas, setEscolhas] = useState<Record<number, EscolhaDaLinha>>({})
  const [erros, setErros] = useState<string[]>([])

  const tipo = tipos.find((t) => t.id === Number(tipoId))
  const intervalo = tipo && descreverIntervalo(tipo)

  const previaQuery = useQuery({
    queryKey: ['manutencoes', 'lote', tipo?.id],
    queryFn: () => manutencoesApi.previaDoLote(tipo!.id),
    enabled: Boolean(tipo),
  })

  const linhas =
    tipo && previaQuery.data
      ? montarLinhas({
          modo,
          tipo,
          veiculos,
          previa: previaQuery.data,
          escolhas,
          dataRealizacao,
          agendarProxima: querProxima && Boolean(intervalo),
          hoje,
        })
      : []
  const marcadas = linhas.filter((l) => l.marcado)
  const doTodos = linhas.filter((l) => entraNoSelecionarTodos(modo, l))
  const todasMarcadas = doTodos.length > 0 && doTodos.every((l) => l.marcado)
  const custos = new Map(
    dividirNota(valorTotal, marcadas.length).map((custo, i) => [marcadas[i].veiculo.id, custo]),
  )
  const exigido = vencimentoExigido(tipo, {
    quilometragemPrevista: marcadas.length > 0 && marcadas.every((l) => l.km) ? 'preenchida' : '',
    dataPrevista: prazo,
  })

  const salvarMutation = useMutation({
    mutationFn: () => {
      const comum = { tipoManutencaoId: tipo!.id, observacao: observacao.trim() || null }
      return modo === 'agendar'
        ? manutencoesApi.agendarLote({
            ...comum,
            dataPrevista: prazo || null,
            itens: marcadas.map((l) => ({ veiculoId: l.veiculo.id, quilometragemPrevista: kmOuNulo(l.km) })),
          })
        : manutencoesApi.registrarLoteRealizado({
            ...comum,
            dataRealizacao,
            valorTotal: valorTotal ? Number(valorTotal) : null,
            itens: marcadas.map((l) => ({
              veiculoId: l.veiculo.id,
              quilometragemRealizada: Number(l.km),
              manutencaoId: l.conclui ? l.pendente!.id : null,
              proxima: l.proxima && {
                quilometragemPrevista: kmOuNulo(l.proxima.quilometragemPrevista),
                dataPrevista: l.proxima.dataPrevista || null,
              },
            })),
          })
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['manutencoes'] })
      if (modo === 'feita') {
        queryClient.invalidateQueries({ queryKey: ['veiculos'] })
        queryClient.invalidateQueries({ queryKey: ['rotas', 'intervalos'] })
        queryClient.invalidateQueries({ queryKey: ['custos'] })
      }
      onFechar()
    },
    onError: (error) => setErros(mensagensDeErro(error, 'Não foi possível lançar o lote. Nada foi gravado.')),
  })

  function mudarLinha(id: number, mudanca: EscolhaDaLinha) {
    setEscolhas((atual) => ({ ...atual, [id]: { ...atual[id], ...mudanca } }))
  }

  function marcarTodas(marcado: boolean) {
    const alvo = marcado ? doTodos : linhas
    setEscolhas((atual) => ({
      ...atual,
      ...Object.fromEntries(alvo.map((l) => [l.veiculo.id, { ...atual[l.veiculo.id], marcado }])),
    }))
  }

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    if (marcadas.length === 0) return setErros(['Selecione ao menos um veículo.'])
    if (marcadas.length > LIMITE_DO_LOTE)
      return setErros([`O lote aceita até ${LIMITE_DO_LOTE} veículos. Há ${marcadas.length} selecionados.`])
    setErros([])
    salvarMutation.mutate()
  }

  const quantidade = marcadas.length > 0 ? ` ${marcadas.length}` : ''

  return (
    <FormDialog
      titulo="Lançar em lote"
      descricao="A mesma manutenção em vários veículos. Se um deles for recusado, nada é gravado."
      textoConfirmar={modo === 'agendar' ? `Agendar${quantidade}` : `Registrar${quantidade}`}
      textoPendente="Salvando…"
      largura={980}
      pending={salvarMutation.isPending}
      erros={erros}
      onSubmit={handleSubmit}
      onCancelar={onFechar}
    >
      <FiltroPilulas<ModoDoLote>
        rotulo="Quando"
        valor={modo}
        onMudar={(novo) => {
          setModo(novo)
          setEscolhas({})
          setErros([])
        }}
        opcoes={[
          { valor: 'agendar', rotulo: 'Vai ser feita' },
          { valor: 'feita', rotulo: 'Já foi feita' },
        ]}
      />

      <SecaoCampos>
        <div className="field">
          <label htmlFor="loteTipo">Tipo</label>
          <select
            id="loteTipo"
            className="input"
            required
            value={tipoId}
            onChange={(e) => {
              setTipoId(e.target.value)
              setEscolhas({})
              setErros([])
            }}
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
        {modo === 'agendar' ? (
          <div className="field">
            <label htmlFor="lotePrazo">Prazo{exigido.prazoOpcional && ' (opcional)'}</label>
            <input
              id="lotePrazo"
              className="input"
              type="date"
              min={hoje}
              required={exigido.prazo}
              value={prazo}
              onChange={(e) => setPrazo(e.target.value)}
            />
          </div>
        ) : (
          <>
            <div className="field">
              <label htmlFor="loteData">Data da realização</label>
              <input
                id="loteData"
                className="input"
                type="date"
                max={hoje}
                required
                value={dataRealizacao}
                onChange={(e) => setDataRealizacao(e.target.value)}
              />
            </div>
            <CampoMoeda id="loteValor" rotulo="Valor total da nota (opcional)" valor={valorTotal} onChange={setValorTotal} />
          </>
        )}
        <div className="field campo-largo">
          <label htmlFor="loteObservacao">Observação (opcional)</label>
          <input
            id="loteObservacao"
            className="input"
            type="text"
            maxLength={500}
            value={observacao}
            onChange={(e) => setObservacao(e.target.value)}
          />
        </div>
        {modo === 'feita' && intervalo && (
          <label className="campo-largo flex items-center gap-2">
            <input type="checkbox" checked={querProxima} onChange={(e) => setQuerProxima(e.target.checked)} />
            Agendar a próxima de cada veículo (a cada {intervalo})
          </label>
        )}
        {tipo && (
          <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
            {modo === 'agendar'
              ? `${exigido.explicacao} O prazo é o mesmo para todos; a quilometragem é de cada veículo.`
              : dataRealizacao === hoje
                ? 'A quilometragem vem do odômetro atual: confira antes de registrar.'
                : 'Em data passada, informe a quilometragem que cada veículo tinha no dia.'}
          </p>
        )}
      </SecaoCampos>

      {tipo && (
        <div className="card card-rolavel shrink-0">
          <table className="table" style={{ minWidth: 820 }}>
            <thead>
              <tr>
                <th>
                  <label className="flex items-center gap-2">
                    <input
                      type="checkbox"
                      checked={todasMarcadas}
                      disabled={doTodos.length === 0}
                      onChange={(e) => marcarTodas(e.target.checked)}
                    />
                    Selecionar todos
                  </label>
                </th>
                <th>Odômetro</th>
                <th>{modo === 'agendar' ? 'Km previsto' : 'Km realizado'}</th>
                {modo === 'feita' && <th>Custo</th>}
                <th>Situação</th>
              </tr>
            </thead>
            <tbody>
              <TableStates
                colSpan={modo === 'feita' ? 5 : 4}
                pending={previaQuery.isPending}
                error={previaQuery.error}
                empty={previaQuery.isSuccess && linhas.length === 0}
                textoCarregando="Carregando veículos…"
                textoErro="Não foi possível carregar os veículos."
                textoVazio="Nenhum veículo ativo."
              />
              {linhas.map((linha) => (
                <LinhaDoVeiculo
                  key={linha.veiculo.id}
                  linha={linha}
                  modo={modo}
                  kmObrigatorio={modo === 'feita' || exigido.km}
                  custo={custos.get(linha.veiculo.id)}
                  mostrarCusto={modo === 'feita'}
                  onMudar={(mudanca) => mudarLinha(linha.veiculo.id, mudanca)}
                />
              ))}
            </tbody>
          </table>
        </div>
      )}
    </FormDialog>
  )
}
