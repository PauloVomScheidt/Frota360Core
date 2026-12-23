import { screen, waitFor } from '@testing-library/react'
import { useQuery } from '@tanstack/react-query'
import { expect, it, vi } from 'vitest'
import { renderizar } from '../test/renderizar'
import { PageHeader } from './AppLayout'

function Tela({ lista, trajeto }: { lista: () => Promise<number>; trajeto: () => Promise<number> }) {
  useQuery({ queryKey: ['veiculos'], queryFn: lista })
  useQuery({ queryKey: ['rota', 'calculo', 1], queryFn: trajeto })
  return <PageHeader titulo="Tela" />
}

it('refaz as consultas da tela, menos o cálculo de trajeto, que é cobrado', async () => {
  const lista = vi.fn().mockResolvedValue(1)
  const trajeto = vi.fn().mockResolvedValue(1)
  const { user } = renderizar(<Tela lista={lista} trajeto={trajeto} />)

  await user.click(await screen.findByRole('button', { name: 'Atualizar' }))

  await waitFor(() => expect(lista).toHaveBeenCalledTimes(2))
  expect(trajeto).toHaveBeenCalledTimes(1)
})
