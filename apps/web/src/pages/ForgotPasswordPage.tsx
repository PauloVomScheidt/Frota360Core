import { useEffect, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { useMutation } from '@tanstack/react-query'
import { esqueciSenha } from '../api/auth'
import { mensagensDeErro } from '../api/errors'
import { ErrorList } from '../components/AppLayout'
import { AuthHeading, AuthScreen } from '../components/AuthScreen'
import { ArrowLeftIcon } from '../components/icons'

/** Espera entre reenvios — o endpoint aceita 5 pedidos por minuto por IP. */
export const ESPERA_REENVIO_SEGUNDOS = 60

const textoSuave = 'color-mix(in srgb, var(--color-text) 60%, transparent)'

export function ForgotPasswordPage() {
  const [email, setEmail] = useState('')
  const [enviadoPara, setEnviadoPara] = useState<string | null>(null)
  const [reenviado, setReenviado] = useState(false)
  const [segundosParaReenviar, setSegundosParaReenviar] = useState(0)

  useEffect(() => {
    if (segundosParaReenviar <= 0) return
    const timer = setTimeout(() => setSegundosParaReenviar((s) => s - 1), 1000)
    return () => clearTimeout(timer)
  }, [segundosParaReenviar])

  // A API responde 200 neutro exista o e-mail ou não, e a confirmação é a mesma nos dois
  // casos. Sem invalidação de cache: a rota é anônima e só dispara um e-mail.
  const enviarMutation = useMutation({
    mutationFn: esqueciSenha,
    onSuccess: (_, { email: destino }) => {
      setReenviado(enviadoPara !== null)
      setEnviadoPara(destino)
      setSegundosParaReenviar(ESPERA_REENVIO_SEGUNDOS)
    },
  })

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    enviarMutation.mutate({ email: email.trim() })
  }

  function reenviar() {
    if (enviadoPara) enviarMutation.mutate({ email: enviadoPara })
  }

  function usarOutroEmail() {
    setEnviadoPara(null)
    setReenviado(false)
    enviarMutation.reset()
  }

  const erros = enviarMutation.isError ? mensagensDeErro(enviarMutation.error, 'Não foi possível enviar o link.') : []

  if (enviadoPara) {
    return (
      <AuthScreen>
        <AuthHeading
          kicker="Recuperar acesso"
          titulo="Verifique seu e-mail"
          descricao={
            <>
              Se houver uma conta para <strong style={{ color: 'var(--color-text)' }}>{enviadoPara}</strong>, você
              receberá um link para criar uma nova senha. O link vale por 30 minutos.
            </>
          }
        />

        <p className="m-0 text-[13px]" style={{ color: textoSuave }}>
          Não chegou em alguns minutos? Confira a caixa de spam ou lixo eletrônico, ou peça um novo link.
        </p>

        <ErrorList mensagens={erros} />

        {reenviado && !enviarMutation.isError && (
          <p className="m-0 text-[13px]" style={{ color: 'var(--color-accent-700)' }}>
            Enviamos um novo link. Use sempre o mais recente.
          </p>
        )}

        <Link
          to="/login"
          className="btn btn-primary w-full justify-center no-underline"
          style={{ padding: 12 }}
        >
          Voltar para login
        </Link>

        <div className="flex items-center justify-between gap-4 text-[13px]">
          <button
            type="button"
            className="btn btn-secondary"
            onClick={reenviar}
            disabled={segundosParaReenviar > 0 || enviarMutation.isPending}
          >
            {enviarMutation.isPending
              ? 'Reenviando…'
              : segundosParaReenviar > 0
                ? `Reenviar em ${segundosParaReenviar} s`
                : 'Reenviar e-mail'}
          </button>
          <button
            type="button"
            className="cursor-pointer border-0 bg-transparent p-0 text-[13px] underline"
            style={{ color: textoSuave }}
            onClick={usarOutroEmail}
          >
            Usar outro e-mail
          </button>
        </div>
      </AuthScreen>
    )
  }

  return (
    <AuthScreen onSubmit={handleSubmit}>
      <Link
        to="/login"
        className="flex w-fit items-center gap-1.5 text-[13px] no-underline hover:!text-[var(--color-accent-700)]"
        style={{ color: textoSuave }}
      >
        <ArrowLeftIcon size={14} /> Voltar para login
      </Link>

      <AuthHeading
        kicker="Recuperar acesso"
        titulo="Esqueci minha senha"
        descricao="Informe o e-mail da sua conta. Enviaremos um link para redefinir sua senha."
      />

      <div className="field">
        <label htmlFor="email">E-mail corporativo</label>
        <input
          id="email"
          className="input"
          type="email"
          placeholder="voce@empresa.com"
          autoComplete="email"
          required
          value={email}
          onChange={(e) => setEmail(e.target.value)}
        />
      </div>

      <ErrorList mensagens={erros} />

      <button
        type="submit"
        className="btn btn-primary w-full justify-center"
        style={{ padding: 12 }}
        disabled={enviarMutation.isPending}
      >
        {enviarMutation.isPending ? 'Enviando…' : 'Enviar link de redefinição'}
      </button>
    </AuthScreen>
  )
}
