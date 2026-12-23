import { screen, waitFor, within } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { DespesasPage } from '../pages/DespesasPage'
import { RotaAtual } from '../test/RotaAtual'
import { capturar, responderJson } from '../test/capturar'
import { fabricarResumo, paginado } from '../test/fabricas'
import { renderizar } from '../test/renderizar'

describe('"Lançar" do menu', () => {
  it('abre o cadastro na tela de destino, uma vez só', async () => {
    capturar('get', '/despesa', responderJson(paginado([])))
    capturar('get', '/despesa/resumo', responderJson(fabricarResumo()))
    const { user } = renderizar(
      <Routes>
        <Route path="/despesas" element={<DespesasPage />} />
        <Route path="*" element={<RotaAtual />} />
      </Routes>,
      { rota: '/despesas', papel: 'Operador' },
    )
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Lançar' }))
    const lista = screen.getByRole('button', { name: 'Lançar' }).parentElement!
    await user.click(within(lista).getByRole('link', { name: 'Despesa' }))

    const dialogo = await screen.findByRole('dialog')
    await user.click(within(dialogo).getByRole('button', { name: 'Cancelar' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })
})
