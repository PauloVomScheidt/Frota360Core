import { act, screen, waitFor } from '@testing-library/react'
import type { UserEvent } from '@testing-library/user-event'
import { HttpResponse } from 'msw'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { capturar, responderErro } from '../test/capturar'
import { renderizar } from '../test/renderizar'
import { ESPERA_REENVIO_SEGUNDOS, ForgotPasswordPage } from './ForgotPasswordPage'

const NEUTRA = 'Se o e-mail estiver cadastrado, você receberá um link para redefinir a senha.'

/** O que a API faz: 200 com a mesma mensagem, exista o e-mail ou não. */
const respostaNeutra = () => () => HttpResponse.json({ sucesso: true, mensagem: NEUTRA, dados: null, erros: null })

async function pedirLink(user: UserEvent, email: string) {
  await user.clear(screen.getByLabelText('E-mail corporativo'))
  await user.type(screen.getByLabelText('E-mail corporativo'), email)
  await user.click(screen.getByRole('button', { name: 'Enviar link de redefinição' }))
}

afterEach(() => {
  vi.useRealTimers()
})

describe('ForgotPasswordPage — pedido', () => {
  it('envia o e-mail e troca o formulário pela confirmação com o endereço digitado', async () => {
    const pedido = capturar('post', '/auth/esqueci-senha', respostaNeutra())
    const { user } = renderizar(<ForgotPasswordPage />, { rota: '/esqueci-senha' })

    await pedirLink(user, '  ana@frota360.teste ')

    expect(await screen.findByRole('heading', { name: 'Verifique seu e-mail' })).toBeInTheDocument()
    expect(screen.getByText('ana@frota360.teste')).toBeInTheDocument()
    expect(screen.queryByLabelText('E-mail corporativo')).not.toBeInTheDocument()
    expect(pedido[0].corpo).toEqual({ email: 'ana@frota360.teste' })
  })

  it('a confirmação é a mesma para e-mail cadastrado e inexistente — não revela qual é qual', async () => {
    capturar('post', '/auth/esqueci-senha', respostaNeutra())
    const { user, container } = renderizar(<ForgotPasswordPage />)

    await pedirLink(user, 'existe@frota360.teste')
    await screen.findByRole('heading', { name: 'Verifique seu e-mail' })
    const depoisDoExistente = container.textContent?.replace('existe@frota360.teste', '')

    await user.click(screen.getByRole('button', { name: 'Usar outro e-mail' }))
    await pedirLink(user, 'naoexiste@frota360.teste')
    await screen.findByText('naoexiste@frota360.teste')

    expect(container.textContent?.replace('naoexiste@frota360.teste', '')).toBe(depoisDoExistente)
    expect(screen.queryByText(/não encontrado|não existe|não cadastrado/i)).not.toBeInTheDocument()
  })

  it('o rate limit (429) aparece com a mensagem da API e mantém o formulário', async () => {
    capturar('post', '/auth/esqueci-senha', responderErro(429, ['Muitas solicitações. Tente mais tarde.']))
    const { user } = renderizar(<ForgotPasswordPage />)
    await pedirLink(user, 'ana@frota360.teste')
    expect(await screen.findByText('Muitas solicitações. Tente mais tarde.')).toBeInTheDocument()
    expect(screen.getByLabelText('E-mail corporativo')).toHaveValue('ana@frota360.teste')
  })

  it('e-mail vazio não é enviado', async () => {
    const pedido = capturar('post', '/auth/esqueci-senha', respostaNeutra())
    const { user } = renderizar(<ForgotPasswordPage />)
    await user.click(screen.getByRole('button', { name: 'Enviar link de redefinição' }))
    expect(screen.getByLabelText('E-mail corporativo')).toBeInvalid()
    expect(pedido).toHaveLength(0)
  })

  it('tem o caminho de volta para o login', () => {
    renderizar(<ForgotPasswordPage />)
    expect(screen.getByRole('link', { name: 'Voltar para login' })).toHaveAttribute('href', '/login')
  })
})

describe('ForgotPasswordPage — confirmação', () => {
  it('reenviar fica bloqueado durante a espera e depois manda o mesmo e-mail', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    const pedido = capturar('post', '/auth/esqueci-senha', respostaNeutra())
    const { user } = renderizar(<ForgotPasswordPage />)

    await pedirLink(user, 'ana@frota360.teste')
    const reenviar = await screen.findByRole('button', { name: `Reenviar em ${ESPERA_REENVIO_SEGUNDOS} s` })
    expect(reenviar).toBeDisabled()

    for (let i = 0; i < ESPERA_REENVIO_SEGUNDOS; i++) {
      await act(() => vi.advanceTimersByTimeAsync(1000))
    }
    await user.click(screen.getByRole('button', { name: 'Reenviar e-mail' }))

    expect(await screen.findByText('Enviamos um novo link. Use sempre o mais recente.')).toBeInTheDocument()
    expect(pedido).toHaveLength(2)
    expect(pedido[1].corpo).toEqual({ email: 'ana@frota360.teste' })
  })

  it('"Usar outro e-mail" volta ao formulário com o endereço para corrigir', async () => {
    capturar('post', '/auth/esqueci-senha', respostaNeutra())
    const { user } = renderizar(<ForgotPasswordPage />)

    await pedirLink(user, 'ana@frota360.teste')
    await user.click(await screen.findByRole('button', { name: 'Usar outro e-mail' }))

    await waitFor(() => expect(screen.getByLabelText('E-mail corporativo')).toHaveValue('ana@frota360.teste'))
  })

  it('o botão principal leva ao login', async () => {
    capturar('post', '/auth/esqueci-senha', respostaNeutra())
    const { user } = renderizar(<ForgotPasswordPage />)

    await pedirLink(user, 'ana@frota360.teste')

    expect(await screen.findByRole('link', { name: 'Voltar para login' })).toHaveAttribute('href', '/login')
  })
})
