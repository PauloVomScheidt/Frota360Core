import type { useExportacao } from '../lib/exportacao'

export function BotaoExportar({ exportacao }: { exportacao: ReturnType<typeof useExportacao> }) {
  return (
    <button type="button" className="btn btn-secondary" onClick={exportacao.exportar} disabled={exportacao.pendente}>
      {exportacao.pendente ? 'Exportando…' : 'Exportar para Excel'}
    </button>
  )
}
