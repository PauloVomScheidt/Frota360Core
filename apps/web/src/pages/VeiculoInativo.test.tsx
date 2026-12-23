import type { ComponentType } from 'react'
import { screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { Role } from '../api/types'
import { capturar, responderJson } from '../test/capturar'
import { fabricarRota, fabricarVeiculo, paginado } from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { AbastecimentosPage } from './AbastecimentosPage'
import { DespesasPage } from './DespesasPage'
import { ManutencoesPage } from './ManutencoesPage'
import { MinhasRotasPage } from './MinhasRotasPage'
import { RotasPage } from './RotasPage'

vi.mock('../lib/googleMaps', () => import('../test/googleMapsFalso'))
vi.mock('../components/CampoEndereco', () => import('../test/mapaFalso'))
vi.mock('../components/MapaRota', () => import('../test/mapaFalso'))

const ATIVO = fabricarVeiculo({ id: 1, placa: 'ATV1A11' })
const VENDIDO = fabricarVeiculo({ id: 2, placa: 'OLD1A11', ativo: false })

const placas = (dialogo: HTMLElement) =>
  within(within(dialogo).getByLabelText('Veículo'))
    .getAllByRole('option')
    .map((o) => o.textContent?.slice(0, 7))
    .filter((t) => t !== 'Selecio')

describe('veículo inativo nos formulários (RN23)', () => {
  it.each<[string, Role, ComponentType, string[]]>([
    ['Nova rota', 'Admin', RotasPage, ['ATV1A11']],
    ['Abrir rota', 'Motorista', MinhasRotasPage, ['ATV1A11']],
    ['Novo abastecimento', 'Admin', AbastecimentosPage, ['ATV1A11']],
    ['Nova manutenção', 'Admin', ManutencoesPage, ['ATV1A11']],
    ['Nova despesa', 'Admin', DespesasPage, ['ATV1A11', 'OLD1A11']],
  ])('%s', async (botao, papel, Tela, esperadas) => {
    capturar('get', '/veiculo', responderJson([VENDIDO, ATIVO]))
    const { user } = renderizar(<Tela />, { papel })
    const abrir = await screen.findByRole('button', { name: botao })
    await vi.waitFor(() => expect(abrir).toBeEnabled())
    await user.click(abrir)
    await vi.waitFor(() => expect(placas(screen.getByRole('dialog'))).toEqual(esperadas))
  })

  it('a edição mantém o veículo que o registro já tinha', async () => {
    capturar('get', '/veiculo', responderJson([VENDIDO, ATIVO]))
    capturar('get', '/rota', responderJson(paginado([fabricarRota({ codigoVeiculo: 2, ativo: false, kmFinal: 51_000 })])))
    const { user } = renderizar(<RotasPage />, { papel: 'Admin' })
    await user.click(await screen.findByRole('button', { name: /^Editar/ }))
    await vi.waitFor(() => expect(placas(screen.getByRole('dialog'))).toEqual(['OLD1A11', 'ATV1A11']))
  })
})
