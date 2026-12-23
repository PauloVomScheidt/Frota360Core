import { mudarTema, useTema } from '../lib/tema'
import { LuaIcon, SolIcon } from './icons'

export function SeletorTema() {
  const tema = useTema()

  return (
    <div role="group" aria-label="Modo de visualização" className="filtro-pilulas seletor-tema">
      <button type="button" aria-label="Modo claro" aria-pressed={tema === 'claro'} onClick={() => mudarTema('claro')}>
        <SolIcon size={19} />
      </button>
      <button type="button" aria-label="Modo escuro" aria-pressed={tema === 'escuro'} onClick={() => mudarTema('escuro')}>
        <LuaIcon size={19} />
      </button>
    </div>
  )
}
