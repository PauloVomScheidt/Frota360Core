import { useState, type FormEvent, type ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { mensagensDeErro } from '../api/errors'
import { rotasApi } from '../api/rotas'
import type { CondutorNoMomento, MotoristaResponse, RotaResponse, VeiculoResponse } from '../api/types'
import { agoraInputDataHora, formatMomento } from '../lib/format'
import { DIAS_ALERTA_ROTA_ABERTA, diasEmAberto } from '../lib/rota'
import { OpcoesDeVeiculo } from './OpcoesDeVeiculo'
import { FormDialog, SecaoCampos } from './Table'

const mutedText = 'var(--color-text-muted)'

export interface MultaIdentificada {
  veiculoId: string
  motoristaId: string
  dataOcorrencia: string
}

const TITULO: Record<CondutorNoMomento['situacao'], string> = {
  Confirmado: 'Condutor identificado',
  Possivel: 'Condutores possíveis',
  SemRegistro: 'Nenhuma rota registrada neste horário',
}

const EXPLICACAO: Record<CondutorNoMomento['situacao'], string> = {
  Confirmado: 'Só esta rota do veículo cobre o momento informado.',
  Possivel:
    'Há rota sem hora registrada ou mais de uma no mesmo momento. Confirme com a equipe antes de indicar o condutor.',
  SemRegistro: 'O veículo pode ter saído sem rota aberta. As rotas mais próximas ajudam a descobrir com quem ele estava.',
}

function RotaDoCondutor({ rota, rotulo, children }: { rota: RotaResponse; rotulo?: string; children?: ReactNode }) {
  const esquecida = rota.ativo && diasEmAberto(rota) >= DIAS_ALERTA_ROTA_ABERTA
  return (
    <li className="flex flex-wrap items-center justify-between gap-3">
      <div className="min-w-0 flex-[1_1_260px]">
        {rotulo && <div className="text-sm" style={{ color: mutedText }}>{rotulo}</div>}
        <strong>{rota.nomeMotorista ?? `#${rota.codigoMotorista}`}</strong>
        <div className="text-sm" style={{ color: mutedText }}>
          {formatMomento(rota.dataInicio)} até {rota.dataFim ? formatMomento(rota.dataFim) : 'agora (rota aberta)'}
        </div>
        <div className="text-sm" style={{ color: mutedText }}>
          {rota.enderecoPartida} → {rota.enderecoChegada}
        </div>
        {esquecida && (
          <span className="tag tag-warning">aberta há {diasEmAberto(rota)} dias, pode ter sido esquecida</span>
        )}
      </div>
      {children}
    </li>
  )
}

/** Quem estava com o veículo num momento (RN26), para identificar o condutor de uma multa. */
export function IdentificarCondutor({
  veiculos,
  motoristas,
  onLancarMulta,
  onFechar,
}: {
  veiculos: VeiculoResponse[]
  motoristas: MotoristaResponse[]
  onLancarMulta?: (multa: MultaIdentificada) => void
  onFechar: () => void
}) {
  const [form, setForm] = useState({ veiculoId: '', momento: '' })
  const [consulta, setConsulta] = useState<typeof form | null>(null)

  const condutorQuery = useQuery({
    queryKey: ['rotas', 'condutor', consulta],
    queryFn: () => rotasApi.condutor(Number(consulta!.veiculoId), consulta!.momento),
    enabled: consulta !== null,
  })

  function mudar(campos: Partial<typeof form>) {
    setForm({ ...form, ...campos })
    // O resultado é do que foi consultado: com outro veículo no campo, ele enganaria.
    setConsulta(null)
  }

  function buscar(e: FormEvent) {
    e.preventDefault()
    if (consulta) condutorQuery.refetch()
    else setConsulta(form)
  }

  const resultado = consulta ? condutorQuery.data : undefined

  // Quem deixou de ser motorista não é aceito na despesa: o campo vai vazio para o usuário decidir.
  const lancar = (rota?: RotaResponse) =>
    onLancarMulta?.({
      veiculoId: form.veiculoId,
      motoristaId: rota && motoristas.some((m) => m.id === rota.codigoMotorista) ? String(rota.codigoMotorista) : '',
      dataOcorrencia: form.momento,
    })

  return (
    <FormDialog
      titulo="Identificar condutor"
      descricao="Informe o veículo e a data e hora que constam na notificação da multa."
      textoConfirmar="Buscar"
      textoPendente="Buscando…"
      largura={760}
      pending={condutorQuery.isFetching}
      erros={
        consulta && condutorQuery.error
          ? mensagensDeErro(condutorQuery.error, 'Não foi possível buscar o condutor.')
          : []
      }
      onSubmit={buscar}
      onCancelar={onFechar}
    >
      <SecaoCampos>
        <div className="field">
          <label htmlFor="veiculoCondutor">Veículo</label>
          <select
            id="veiculoCondutor"
            className="input"
            required
            value={form.veiculoId}
            onChange={(e) => mudar({ veiculoId: e.target.value })}
          >
            <option value="">Selecione…</option>
            <OpcoesDeVeiculo veiculos={veiculos} />
          </select>
        </div>
        <div className="field">
          <label htmlFor="momentoCondutor">Data e hora da infração</label>
          <input
            id="momentoCondutor"
            className="input"
            type="datetime-local"
            required
            max={agoraInputDataHora()}
            value={form.momento}
            onChange={(e) => mudar({ momento: e.target.value })}
          />
        </div>
      </SecaoCampos>

      {resultado && (
        <section aria-live="polite" className="flex flex-col gap-3">
          <div>
            <h3 className="dialog-secao-titulo">{TITULO[resultado.situacao]}</h3>
            <p className="m-0 text-sm" style={{ color: mutedText }}>
              {EXPLICACAO[resultado.situacao]}
            </p>
          </div>
          <ul className="m-0 flex list-none flex-col gap-4 p-0">
            {resultado.rotas.map((rota) => (
              <RotaDoCondutor key={rota.id} rota={rota}>
                {onLancarMulta && (
                  <button
                    type="button"
                    className="btn btn-secondary btn-p"
                    aria-label={`Lançar multa para ${rota.nomeMotorista}`}
                    onClick={() => lancar(rota)}
                  >
                    Lançar multa
                  </button>
                )}
              </RotaDoCondutor>
            ))}
            {resultado.anterior && <RotaDoCondutor rota={resultado.anterior} rotulo="Rota anterior" />}
            {resultado.seguinte && <RotaDoCondutor rota={resultado.seguinte} rotulo="Rota seguinte" />}
          </ul>
          {resultado.situacao === 'SemRegistro' && onLancarMulta && (
            <div>
              <button type="button" className="btn btn-secondary btn-p" onClick={() => lancar()}>
                Lançar multa e escolher o motorista
              </button>
            </div>
          )}
          <p className="aviso m-0">
            A empresa tem 30 dias, contados da notificação da autuação, para indicar o condutor. Sem a indicação, recebe
            outra multa, de duas vezes o valor da original (CTB, art. 257).
          </p>
        </section>
      )}
    </FormDialog>
  )
}
