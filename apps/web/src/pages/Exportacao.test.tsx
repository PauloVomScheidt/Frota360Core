import type { ComponentType } from 'react'
import { screen, waitFor } from '@testing-library/react'
import { HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { Role } from '../api/types'
import { capturar, responderErro } from '../test/capturar'
import { renderizar } from '../test/renderizar'
import { AbastecimentosPage } from './AbastecimentosPage'
import { CustosPage } from './CustosPage'
import { DespesasPage } from './DespesasPage'
import { ManutencoesPage } from './ManutencoesPage'

const planilha = () => new HttpResponse(new Uint8Array([80, 75, 3, 4]))
const botao = () => screen.findByRole('button', { name: 'Exportar para Excel' })

let baixados: string[]

beforeEach(() => {
  baixados = []
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 10, 12, 10, 0))
  // O jsdom não implementa object URL nem download.
  URL.createObjectURL = vi.fn(() => 'blob:planilha')
  URL.revokeObjectURL = vi.fn()
  vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
    baixados.push(this.download)
  })
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.useRealTimers()
})

describe('Exportar para Excel', () => {
  it.each<[string, ComponentType]>([
    ['custo', CustosPage],
    ['abastecimento', AbastecimentosPage],
    ['despesa', DespesasPage],
    ['manutencao', ManutencoesPage],
  ])('%s: leva o filtro da tela, sem paginação, e baixa o arquivo', async (recurso, Tela) => {
    const exportar = capturar('get', `/${recurso}/exportar`, planilha)
    const { user } = renderizar(<Tela />, { papel: 'Operador' })
    await screen.findAllByRole('option', { name: /ABC1D01/ })
    await user.selectOptions(screen.getByRole('combobox', { name: /ve[ií]culo/i }), '1')
    await user.click(await botao())

    await waitFor(() => expect(baixados).toHaveLength(1))
    expect(baixados[0]).toMatch(/^(custos|abastecimentos|despesas|manutencoes)-2026-11-12\.xlsx$/)
    expect(exportar[0].params).toMatchObject({ veiculoId: '1' })
    expect(exportar[0].params).not.toHaveProperty('pagina')
  })

  it.each<[string, Record<string, string>]>([
    ['Todas', { status: 'Pendente' }],
    ['Atrasadas', { status: 'Pendente', situacao: 'Atrasada' }],
    ['Vencendo', { status: 'Pendente', situacao: 'Vencendo' }],
    ['Em dia', { status: 'Pendente', situacao: 'EmDia' }],
    ['Histórico', { status: 'Realizada' }],
  ])('manutenções: a pílula "%s" vira filtro da planilha', async (pilula, esperado) => {
    const exportar = capturar('get', '/manutencao/exportar', planilha)
    const { user } = renderizar(<ManutencoesPage />, { papel: 'Admin' })
    await user.click(screen.getByRole('button', { name: new RegExp(`^${pilula}`) }))
    await user.click(await botao())
    await waitFor(() => expect(exportar).toHaveLength(1))
    expect(exportar[0].params).toEqual(esperado)
  })

  it('acima do limite (422) mostra o motivo, mesmo com o envelope chegando como Blob', async () => {
    const mensagem = 'O filtro tem 12.000 linhas. Escolha um período menor.'
    capturar('get', '/custo/exportar', responderErro(422, [mensagem]))
    const { user } = renderizar(<CustosPage />, { papel: 'Admin' })
    await user.click(await botao())
    expect(await screen.findByText(mensagem)).toBeInTheDocument()
    expect(baixados).toHaveLength(0)
  })

  it.each<[Role, ComponentType]>([
    ['Motorista', AbastecimentosPage],
    ['Motorista', ManutencoesPage],
  ])('%s não exporta', async (papel, Tela) => {
    renderizar(<Tela />, { papel })
    await screen.findByRole('heading', { level: 1 })
    expect(screen.queryByRole('button', { name: 'Exportar para Excel' })).not.toBeInTheDocument()
  })
})
