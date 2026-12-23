import { useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { alterarSenha } from '../api/auth'
import { usuariosApi } from '../api/usuarios'
import { mensagensDeErro } from '../api/errors'
import { tokenStorage } from '../api/tokenStorage'
import { pode } from '../auth/permissions'
import { validarSenha } from '../auth/senha'
import { notificarMudancaDeSessao, useSession } from '../auth/useSession'
import { AppLayout, ErrorList, PageHeader } from '../components/AppLayout'
import { Bloco } from '../components/Blocos'
import { CampoSenha } from '../components/CampoSenha'
import { formatCnpj, formatDate, hojeInputDate, mascaraCpf, paraInputDate, somenteDigitos } from '../lib/format'

const mutedText = 'var(--color-text-muted)'
/**
 * Rota `/perfil` — a única tela sem gate de papel: qualquer autenticado edita o próprio
 * cadastro, o Motorista inclusive, que é justamente quem tem CPF.
 *
 * É o caminho do direito de correção da LGPD (Art. 18, III). Corrigir dado pessoal alheio
 * não passa por aqui nem por lugar nenhum: o titular é quem edita.
 */
export function PerfilPage() {
  const queryClient = useQueryClient()
  const sessao = useSession()

  const perfilQuery = useQuery({ queryKey: ['perfil'], queryFn: usuariosApi.getPerfil })

  const [nome, setNome] = useState('')
  const [cpf, setCpf] = useState('')
  const [dataNascimento, setDataNascimento] = useState('')
  const [recebeResumo, setRecebeResumo] = useState(true)
  const [errosLocais, setErrosLocais] = useState<string[]>([])
  const [salvo, setSalvo] = useState(false)
  const [carregadoDoId, setCarregadoDoId] = useState<number | null>(null)

  // Preenche o formulário quando o perfil chega — sem isto, salvar apagaria o que já existe.
  // O ajuste é durante o render (e não num efeito) porque a fonte é o próprio estado do
  // componente, não um sistema externo; o `id` guardado impede que um refetch depois de
  // uma edição descarte o que a pessoa está digitando.
  const perfil = perfilQuery.data
  if (perfil && perfil.id !== carregadoDoId) {
    setCarregadoDoId(perfil.id)
    setNome(perfil.nome)
    setCpf(perfil.cpf ? mascaraCpf(perfil.cpf) : '')
    setDataNascimento(paraInputDate(perfil.dataNascimento))
    setRecebeResumo(perfil.recebeResumoSemanal)
  }
  const escolheResumo = pode.receberResumoSemanal(perfil?.role)

  const salvarMutation = useMutation({
    mutationFn: usuariosApi.atualizarPerfil,
    onSuccess: (atualizado) => {
      setSalvo(true)
      // As duas listas exibem nome e CPF; `perfil` é a fonte desta própria tela.
      queryClient.invalidateQueries({ queryKey: ['perfil'] })
      queryClient.invalidateQueries({ queryKey: ['motoristas'] })
      queryClient.invalidateQueries({ queryKey: ['usuarios'] })
      queryClient.invalidateQueries({ queryKey: ['documentos'] })
      // O claim `name` do token só muda no próximo refresh: corrigimos a sessão local
      // para o header não continuar mostrando o nome antigo.
      tokenStorage.atualizarNome(atualizado.nome)
      notificarMudancaDeSessao()
    },
  })

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    setSalvo(false)

    const erros: string[] = []
    if (nome.trim().length < 2) erros.push('Informe seu nome completo.')

    const digitos = somenteDigitos(cpf)
    if (digitos.length > 0 && digitos.length !== 11) erros.push('O CPF deve ter 11 dígitos.')

    setErrosLocais(erros)
    if (erros.length > 0) return

    // Em branco vira `undefined`: o back grava nulo, e não string vazia.
    salvarMutation.mutate({
      nome: nome.trim(),
      cpf: digitos || undefined,
      dataNascimento: dataNascimento || undefined,
      ...(escolheResumo && { recebeResumoSemanal: recebeResumo }),
    })
  }

  const erros =
    errosLocais.length > 0
      ? errosLocais
      : salvarMutation.isError
        ? mensagensDeErro(salvarMutation.error, 'Não foi possível salvar o perfil.')
        : perfilQuery.isError
          ? mensagensDeErro(perfilQuery.error, 'Não foi possível carregar seu perfil.')
          : []

  return (
    <AppLayout>
      <PageHeader
        titulo="Meu perfil"
        subtitulo="Corrija seus dados pessoais. Estas informações são suas e só você as edita."
      />

      <div className="grid grid-cols-1 items-start gap-[18px] xl:grid-cols-2">
        <Bloco titulo="Dados pessoais">
          <form onSubmit={handleSubmit} className="card flex flex-col gap-4 p-5">
            <div className="field">
              <label htmlFor="nome">Nome completo</label>
              <input
                id="nome"
                className="input"
                type="text"
                autoComplete="name"
                required
                disabled={perfilQuery.isPending}
                value={nome}
                onChange={(e) => setNome(e.target.value)}
              />
            </div>

            <div className="field">
              <label htmlFor="cpf">CPF (opcional)</label>
              <input
                id="cpf"
                className="input"
                type="text"
                inputMode="numeric"
                placeholder="000.000.000-00"
                autoComplete="off"
                disabled={perfilQuery.isPending}
                value={cpf}
                onChange={(e) => setCpf(mascaraCpf(e.target.value))}
              />
              <span className="text-sm" style={{ color: mutedText }}>
                Deixe em branco para remover o CPF do seu cadastro.
              </span>
            </div>

            <div className="field">
              <label htmlFor="dataNascimento">Data de nascimento (opcional)</label>
              <input
                id="dataNascimento"
                className="input"
                type="date"
                autoComplete="bday"
                disabled={perfilQuery.isPending}
                value={dataNascimento}
                onChange={(e) => setDataNascimento(e.target.value)}
              />
            </div>

            {escolheResumo && (
              <div className="flex flex-col gap-1">
                <label className="flex items-center gap-2">
                  <input
                    type="checkbox"
                    checked={recebeResumo}
                    onChange={(e) => setRecebeResumo(e.target.checked)}
                  />
                  Receber o resumo semanal por e-mail
                </label>
                <span className="text-sm" style={{ color: mutedText }}>
                  Às segundas-feiras, as manutenções e os documentos vencidos ou perto de vencer. Sem pendência, nada é enviado.
                </span>
              </div>
            )}

            {/* E-mail é a chave de login e o papel é concedido pelo administrador: nenhum dos
                dois se altera aqui, mas mostrá-los evita a pergunta de onde alterar. */}
            <div className="flex flex-col gap-1 pt-1 text-sm" style={{ color: mutedText }}>
              <span>
                E-mail: <strong style={{ color: 'var(--color-text)' }}>{perfil?.email ?? sessao?.email ?? '—'}</strong> — é a
                chave de acesso e só muda por solicitação ao administrador.
              </span>
              <span>
                Permissão: <strong style={{ color: 'var(--color-text)' }}>{perfil?.role ?? sessao?.role ?? '—'}</strong> —
                concedida pelo administrador da empresa.
              </span>
              <span>
                Empresa:{' '}
                <strong style={{ color: 'var(--color-text)' }}>{perfil?.nomeEmpresa || sessao?.nomeEmpresa || '—'}</strong>
                {perfil?.cnpjEmpresa && <> · CNPJ {formatCnpj(perfil.cnpjEmpresa)}</>} — a conta à qual seu acesso
                pertence.
              </span>
              {perfil?.validadeCnh && (
                <span>
                  CNH:{' '}
                  <strong style={{ color: 'var(--color-text)' }}>
                    {paraInputDate(perfil.validadeCnh) < hojeInputDate() ? 'venceu em' : 'válida até'}{' '}
                    {formatDate(perfil.validadeCnh)}
                  </strong>{' '}
                  — se a data estiver errada, peça a correção à gestão.
                </span>
              )}
            </div>

            <ErrorList mensagens={erros} />

            {salvo && !salvarMutation.isError && (
              <span className="text-sm" style={{ color: 'var(--color-accent-700)' }}>
                Perfil atualizado com sucesso.
              </span>
            )}

            <div>
              <button
                type="submit"
                className="btn btn-primary"
                disabled={salvarMutation.isPending || perfilQuery.isPending}
              >
                {salvarMutation.isPending ? 'Salvando…' : 'Salvar alterações'}
              </button>
            </div>
          </form>
        </Bloco>

        <AlterarSenhaForm />
      </div>
    </AppLayout>
  )
}

function AlterarSenhaForm() {
  const [senhaAtual, setSenhaAtual] = useState('')
  const [novaSenha, setNovaSenha] = useState('')
  const [confirmacao, setConfirmacao] = useState('')
  const [errosLocais, setErrosLocais] = useState<string[]>([])
  const [alterada, setAlterada] = useState(false)

  const alterarMutation = useMutation({
    mutationFn: alterarSenha,
    onSuccess: () => {
      setAlterada(true)
      setSenhaAtual('')
      setNovaSenha('')
      setConfirmacao('')
      notificarMudancaDeSessao()
    },
  })

  function handleSubmit(e: FormEvent) {
    e.preventDefault()
    setAlterada(false)

    const erros: string[] = []
    if (!senhaAtual) erros.push('Informe a senha atual.')
    erros.push(...validarSenha(novaSenha, confirmacao))
    if (senhaAtual && novaSenha === senhaAtual) erros.push('A nova senha deve ser diferente da atual.')

    setErrosLocais(erros)
    if (erros.length > 0) return

    alterarMutation.mutate({ senhaAtual, novaSenha, confirmacaoSenha: confirmacao })
  }

  const erros =
    errosLocais.length > 0
      ? errosLocais
      : alterarMutation.isError
        ? mensagensDeErro(alterarMutation.error, 'Não foi possível alterar a senha.')
        : []

  return (
    <Bloco titulo="Alterar senha">
      <form onSubmit={handleSubmit} aria-label="Alterar senha" className="card flex flex-col gap-4 p-5">
          <span className="text-sm" style={{ color: mutedText }}>
            Mínimo de 6 caracteres, com ao menos 1 letra maiúscula e 1 número. Os outros dispositivos conectados serão
            desconectados.
          </span>

        <CampoSenha
          id="senhaAtual"
          rotulo="Senha atual"
          autoComplete="current-password"
          valor={senhaAtual}
          onChange={setSenhaAtual}
        />
        <CampoSenha id="novaSenha" rotulo="Nova senha" autoComplete="new-password" valor={novaSenha} onChange={setNovaSenha} />
        <CampoSenha
          id="confirmacaoSenha"
          rotulo="Confirmar nova senha"
          autoComplete="new-password"
          valor={confirmacao}
          onChange={setConfirmacao}
        />

        <ErrorList mensagens={erros} />

        {alterada && !alterarMutation.isError && (
          <span className="text-sm" style={{ color: 'var(--color-accent-700)' }}>
            Senha alterada com sucesso.
          </span>
        )}

        <div>
          <button type="submit" className="btn btn-primary" disabled={alterarMutation.isPending}>
            {alterarMutation.isPending ? 'Alterando…' : 'Alterar senha'}
          </button>
        </div>
      </form>
    </Bloco>
  )
}
