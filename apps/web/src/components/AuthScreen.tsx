import type { FormEvent, ReactNode } from 'react'
import { Link } from 'react-router-dom'
import caminhao from '../assets/caminhao.svg'
import { Wordmark } from './Logo'
import { SeletorTema } from './SeletorTema'

/** A casca de toda tela de acesso: marca à esquerda, formulário à direita. */
export function AuthScreen({
  largura = 410,
  onSubmit,
  children,
}: {
  largura?: number
  onSubmit?: (e: FormEvent) => void
  children: ReactNode
}) {
  return (
    <div className="acesso">
      <div className="acesso-marca">
        <Link to="/" aria-label="Frota 360 — início">
          <Wordmark altura={38} tom="claro" />
        </Link>
        <p className="acesso-frase">Comece o dia sabendo o que revisar.</p>
        <img className="acesso-arte" src={caminhao} alt="" />
      </div>
      <main className="acesso-area">
        <div className="flex justify-end">
          <SeletorTema />
        </div>
        <form onSubmit={onSubmit} className="acesso-formulario" style={{ maxWidth: largura }}>
          {children}
        </form>
      </main>
    </div>
  )
}

export function AuthHeading({
  kicker,
  titulo,
  descricao,
}: {
  kicker?: string
  titulo: string
  descricao?: ReactNode
}) {
  return (
    <div>
      {kicker && (
        <div className="mb-2 font-semibold" style={{ color: 'var(--color-link)' }}>
          {kicker}
        </div>
      )}
      <h1>{titulo}</h1>
      {descricao && (
        <p className="!mt-3 !mb-0" style={{ color: 'var(--color-text-2)' }}>
          {descricao}
        </p>
      )}
    </div>
  )
}
