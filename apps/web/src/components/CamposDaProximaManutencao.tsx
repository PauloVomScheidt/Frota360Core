import { diaSeguinte, type EscolhaDaProxima, type ProximaResolvida } from '../lib/proximaManutencao'
import { formatDate } from '../lib/format'
import { previstaPara } from '../lib/vencimento'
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
  const { jaAgendada, exigido } = proxima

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
          Este veículo já tem a mesma manutenção agendada {previstaPara(jaAgendada)}
          {jaAgendada.quilometragemPrevista != null && jaAgendada.dataPrevista && `, até ${formatDate(jaAgendada.dataPrevista)}`}.
        </p>
      )}
      {proxima.agendar && (
        <>
          <div className="field">
            <label htmlFor="kmDaProxima">Quilometragem da próxima{exigido.kmOpcional && ' (opcional)'}</label>
            <input
              id="kmDaProxima"
              className="input"
              type="number"
              min={Number(quilometragemRealizada) + 1}
              max={2000000}
              required={exigido.km}
              value={proxima.quilometragemPrevista}
              onChange={(e) => onMudar({ quilometragemPrevista: e.target.value })}
            />
          </div>
          <div className="field">
            <label htmlFor="prazoDaProxima">Prazo da próxima{exigido.prazoOpcional && ' (opcional)'}</label>
            <input
              id="prazoDaProxima"
              className="input"
              type="date"
              min={diaSeguinte(dataRealizacao)}
              required={exigido.prazo}
              value={proxima.dataPrevista}
              onChange={(e) => onMudar({ dataPrevista: e.target.value })}
            />
          </div>
          <p className="campo-largo m-0 text-sm" style={{ color: mutedText }}>
            {exigido.explicacao}
          </p>
        </>
      )}
    </SecaoCampos>
  )
}
