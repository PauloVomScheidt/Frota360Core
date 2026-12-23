import { diaSeguinte, type EscolhaDaProxima, type ProximaResolvida } from '../lib/proximaManutencao'
import { formatDate, formatKm } from '../lib/format'
import { SecaoCampos } from './Table'

const mutedText = 'var(--color-text-muted)'

export function CamposDaProximaManutencao({
  proxima,
  quilometragemRealizada,
  dataRealizacao,
  onMudar,
}: {
  proxima: ProximaResolvida
  quilometragemRealizada: string
  dataRealizacao: string
  onMudar: (mudanca: EscolhaDaProxima) => void
}) {
  const { jaAgendada } = proxima

  return (
    <SecaoCampos titulo="Próxima manutenção">
      <label className="campo-largo flex items-center gap-2">
        <input
          type="checkbox"
          checked={proxima.agendar}
          onChange={(e) => onMudar({ agendar: e.target.checked })}
        />
        Agendar a próxima ao concluir
      </label>
      {jaAgendada && (
        <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
          Este veículo já tem a mesma manutenção agendada para {formatKm(jaAgendada.quilometragemPrevista)}
          {jaAgendada.dataPrevista && `, até ${formatDate(jaAgendada.dataPrevista)}`}.
        </p>
      )}
      {proxima.agendar && (
        <>
          <div className="field">
            <label htmlFor="kmDaProxima">Quilometragem da próxima</label>
            <input
              id="kmDaProxima"
              className="input"
              type="number"
              min={Number(quilometragemRealizada) + 1}
              max={2000000}
              required
              value={proxima.quilometragemPrevista}
              onChange={(e) => onMudar({ quilometragemPrevista: e.target.value })}
            />
          </div>
          <div className="field">
            <label htmlFor="prazoDaProxima">Prazo da próxima (opcional)</label>
            <input
              id="prazoDaProxima"
              className="input"
              type="date"
              min={diaSeguinte(dataRealizacao)}
              value={proxima.dataPrevista}
              onChange={(e) => onMudar({ dataPrevista: e.target.value })}
            />
          </div>
        </>
      )}
    </SecaoCampos>
  )
}
