import { useEffect, useRef, useState, type FormEvent } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { mensagensDeErro } from '../api/errors'
import { rotasApi } from '../api/rotas'
import type { IntervaloSemRota, RotaResponse } from '../api/types'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { formatKm, formatMomento } from '../lib/format'
import { usePaginacao } from '../lib/paginacao'
import { ErrorList } from './AppLayout'
import { FiltroPilulas } from './Blocos'
import { Paginacao } from './Table'

const mutedText = 'var(--color-text-muted)'

const chave = (i: IntervaloSemRota) => `${i.veiculoId}-${i.kmDe}`

function RotaVizinha({ rotulo, rota }: { rotulo: string; rota?: RotaResponse | null }) {
  if (!rota) return null
  return (
    <div className="min-w-0 flex-[1_1_240px]">
      <div style={{ color: mutedText }}>{rotulo}</div>
      <div>
        {rota.enderecoPartida} → {rota.enderecoChegada}
      </div>
      <div style={{ color: mutedText }}>{rota.nomeMotorista ?? `#${rota.codigoMotorista}`}</div>
    </div>
  )
}

function ExplicarIntervalo({ intervalo, onFechar }: { intervalo: IntervaloSemRota; onFechar: () => void }) {
  const queryClient = useQueryClient()
  const [explicacao, setExplicacao] = useState(intervalo.explicacao ?? '')
  const mutation = useMutation({
    mutationFn: () => rotasApi.explicarIntervalo(intervalo.seguinte!.id, explicacao),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['rotas', 'intervalos'] })
      onFechar()
    },
  })
  const campo = useRef<HTMLInputElement>(null)
  useEffect(() => campo.current?.focus(), [])
  const id = `explicacao-${chave(intervalo)}`

  function salvar(e: FormEvent) {
    e.preventDefault()
    mutation.mutate()
  }

  return (
    <form onSubmit={salvar} className="flex flex-col gap-3">
      <ErrorList mensagens={mutation.error ? mensagensDeErro(mutation.error, 'Não foi possível gravar a explicação.') : []} />
      <div className="field">
        <label htmlFor={id}>O que explica essa quilometragem?</label>
        <input
          id={id}
          className="input"
          required
          ref={campo}
          maxLength={200}
          placeholder="Ex.: levado à oficina, rota esquecida, km digitado errado"
          value={explicacao}
          onChange={(e) => setExplicacao(e.target.value)}
        />
      </div>
      <div className="flex flex-wrap gap-2">
        <button type="submit" className="btn btn-primary btn-p" disabled={mutation.isPending}>
          {mutation.isPending ? 'Salvando…' : 'Salvar explicação'}
        </button>
        <button type="button" className="btn btn-secondary btn-p" onClick={onFechar} disabled={mutation.isPending}>
          Cancelar
        </button>
      </div>
    </form>
  )
}

function Intervalo({ intervalo }: { intervalo: IntervaloSemRota }) {
  const user = useSession()
  const [explicando, setExplicando] = useState(false)
  const { anterior, seguinte, abastecimentos, explicacao } = intervalo
  const placa = intervalo.veiculoPlaca

  return (
    <li className="card flex flex-col gap-3 p-4 text-sm">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <strong className="text-base">
            {placa} — {formatKm(intervalo.km)}
          </strong>
          <div style={{ color: mutedText }}>
            De {formatKm(intervalo.kmDe)} a {formatKm(intervalo.kmAte)}
            {anterior?.dataFim && `, entre ${formatMomento(anterior.dataFim)} e `}
            {anterior?.dataFim && (seguinte ? formatMomento(seguinte.dataInicio) : 'agora')}
          </div>
        </div>
        {!explicando && seguinte && pode.explicarKmSemRota(user?.role) && (
          <button
            type="button"
            className="btn btn-secondary btn-p"
            aria-label={`${explicacao ? 'Corrigir explicação' : 'Explicar'} de ${placa}, ${formatKm(intervalo.km)}`}
            onClick={() => setExplicando(true)}
          >
            {explicacao ? 'Corrigir explicação' : 'Explicar'}
          </button>
        )}
      </div>

      <div className="flex flex-wrap gap-4">
        <RotaVizinha rotulo="Rota anterior" rota={anterior} />
        <RotaVizinha rotulo="Rota seguinte" rota={seguinte} />
      </div>

      {abastecimentos.length > 0 && (
        <div>
          <span style={{ color: mutedText }}>Abastecido no intervalo: </span>
          {abastecimentos.map((a) => `${formatMomento(a.data)} com ${formatKm(a.odometro)}`).join('; ')}
        </div>
      )}
      {!seguinte && (
        <div style={{ color: mutedText }}>Dá para explicar quando a próxima rota deste veículo for aberta.</div>
      )}
      {explicando ? (
        <ExplicarIntervalo intervalo={intervalo} onFechar={() => setExplicando(false)} />
      ) : (
        explicacao && (
          <div>
            <span style={{ color: mutedText }}>Explicação: </span>
            {explicacao}
          </div>
        )
      )}
    </li>
  )
}

function ListaDeIntervalos({ intervalos, vazio }: { intervalos: IntervaloSemRota[]; vazio: string }) {
  const p = usePaginacao(intervalos)
  if (intervalos.length === 0) return <p className="m-0">{vazio}</p>
  return (
    <>
      <ul className="m-0 flex list-none flex-col gap-3 p-0">
        {p.itensDaPagina.map((i) => (
          <Intervalo key={chave(i)} intervalo={i} />
        ))}
      </ul>
      <Paginacao {...p} />
    </>
  )
}

/** Faixa de `/rotas` com os km que ninguém registrou (RN31). */
export function FaixaDeKmSemRota({ intervalos, onVer }: { intervalos: IntervaloSemRota[]; onVer: () => void }) {
  if (intervalos.length === 0) return null
  const km = intervalos.reduce((total, i) => total + i.km, 0)
  return (
    <div className="aviso flex flex-wrap items-center justify-between gap-3">
      <span role="status">
        <strong>
          {intervalos.length === 1 ? '1 intervalo' : `${intervalos.length} intervalos`} para conferir, {formatKm(km)} sem
          rota registrada.
        </strong>{' '}
        Pode ser rota esquecida ou número digitado errado.
      </span>
      <button type="button" className="btn btn-secondary" onClick={onVer}>
        Ver quais
      </button>
    </div>
  )
}

type Situacao = 'explicar' | 'explicados'

/** Conteúdo da aba "Km sem rota" de `/rotas`. */
export function IntervalosSemRota({
  paraExplicar,
  explicados,
}: {
  paraExplicar: IntervaloSemRota[]
  explicados: IntervaloSemRota[]
}) {
  const [situacao, setSituacao] = useState<Situacao>('explicar')
  return (
    <div className="card flex flex-col gap-4 p-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="m-0 text-sm" style={{ color: mutedText }}>
          O veículo andou mais de 10 km entre uma rota e outra. Pode ser rota esquecida, ida à oficina ou número
          digitado errado.
        </p>
        <FiltroPilulas<Situacao>
          rotulo="Explicação"
          valor={situacao}
          onMudar={setSituacao}
          opcoes={[
            { valor: 'explicar', rotulo: 'Para explicar', quantidade: paraExplicar.length },
            { valor: 'explicados', rotulo: 'Explicados', quantidade: explicados.length },
          ]}
        />
      </div>
      <ListaDeIntervalos
        key={situacao}
        intervalos={situacao === 'explicar' ? paraExplicar : explicados}
        vazio={situacao === 'explicar' ? 'Nenhum km sem rota para explicar.' : 'Nenhum intervalo explicado ainda.'}
      />
    </div>
  )
}
