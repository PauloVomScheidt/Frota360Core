import { useState, type FormEvent } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { login } from '../api/auth'
import { mensagensDeErro } from '../api/errors'
import { rotaInicial } from '../auth/permissions'
import { notificarMudancaDeSessao } from '../auth/useSession'
import { ErrorList } from '../components/AppLayout'
import { AuthHeading, AuthScreen } from '../components/AuthScreen'
import { CampoSenha } from '../components/CampoSenha'

export function LoginPage() {
  const navigate = useNavigate()
  const location = useLocation()
  const queryClient = useQueryClient()
  const origem = (location.state as { from?: string } | null)?.from

  const [email, setEmail] = useState('')
  const [senha, setSenha] = useState('')

  const loginMutation = useMutation({
    mutationFn: login,
    onSuccess: (auth) => {
      // `/login` não é bloqueada para quem já está autenticado — nada impede alguém de
      // trocar de conta nesta mesma aba sem recarregar a página. Sem isto, o cache do
      // React Query (chaves como `['veiculos']` não carregam a empresa) poderia mostrar,
      // por até o staleTime, dado de uma empresa que não é mais a do usuário logado.
      queryClient.clear()
      notificarMudancaDeSessao()
      // Sem uma tela de origem, o destino depende do papel: o motorista vai para as
      // rotas dele, e não para um painel de gestão que o guard devolveria.
      navigate(origem ?? rotaInicial(auth.role), { replace: true })
    },
  })

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    loginMutation.mutate({ email, senha })
  }

  return (
    <AuthScreen onSubmit={handleSubmit}>
      <AuthHeading titulo="Entrar" descricao="Use o e-mail e a senha da sua conta." />

      <div className="field">
        <label htmlFor="email">E-mail</label>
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

      <CampoSenha id="senha" rotulo="Senha" autoComplete="current-password" required valor={senha} onChange={setSenha} />

      <Link to="/esqueci-senha" className="w-fit font-semibold">
        Esqueci minha senha
      </Link>

      {loginMutation.isError && (
        <ErrorList mensagens={mensagensDeErro(loginMutation.error, 'Não foi possível entrar.')} />
      )}

      <button type="submit" className="btn btn-primary w-full" disabled={loginMutation.isPending}>
        {loginMutation.isPending ? 'Entrando…' : 'Entrar'}
      </button>

      <div className="acesso-rodape">
        <strong style={{ color: 'var(--color-text)' }}>Ainda não tem acesso?</strong> Ele é criado por convite. Fale com o
        administrador da sua empresa para receber o seu.
      </div>
    </AuthScreen>
  )
}
