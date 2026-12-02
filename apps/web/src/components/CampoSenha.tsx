import { useState } from 'react'
import { EyeIcon, EyeOffIcon } from './icons'

interface CampoSenhaProps {
  id: string
  rotulo: string
  autoComplete: 'current-password' | 'new-password'
  valor: string
  onChange: (valor: string) => void
  placeholder?: string
  required?: boolean
}

/** Campo de senha com o olho de mostrar/ocultar — cada campo alterna só a si mesmo. */
export function CampoSenha({ id, rotulo, autoComplete, valor, onChange, placeholder, required }: Readonly<CampoSenhaProps>) {
  const [visivel, setVisivel] = useState(false)

  return (
    <div className="field">
      <label htmlFor={id}>{rotulo}</label>
      <div className="relative flex">
        <input
          id={id}
          className="input w-full pr-10"
          type={visivel ? 'text' : 'password'}
          autoComplete={autoComplete}
          placeholder={placeholder}
          required={required}
          value={valor}
          onChange={(e) => onChange(e.target.value)}
        />
        <button
          type="button"
          className="absolute top-0 right-0 bottom-0 flex w-10 cursor-pointer items-center justify-center border-0 bg-transparent"
          style={{ color: 'color-mix(in srgb, var(--color-text) 55%, transparent)' }}
          onClick={() => setVisivel((v) => !v)}
          aria-label={`${visivel ? 'Ocultar' : 'Mostrar'} ${rotulo.toLowerCase()}`}
        >
          {visivel ? <EyeOffIcon size={16} /> : <EyeIcon size={16} />}
        </button>
      </div>
    </div>
  )
}
