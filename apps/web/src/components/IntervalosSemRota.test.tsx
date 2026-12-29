import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { IntervaloSemRota, Role } from '../api/types'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { fabricarRota, paginado } from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { RotasPage } from '../pages/RotasPage'

const ENTRE_ROTAS: IntervaloSemRota = {
  veiculoId: 1,
  veiculoPlaca: 'ABC1D01',
  veiculoNome: 'Strada',
  kmDe: 50_000,
  kmAte: 50_080,
  km: 80,
  anterior: fabricarRota({ id: 1, nomeMotorista: 'Carla Souza', dataFim: '2026-12-01T18:00:00' }),
  seguinte: fabricarRota({ id: 2, nomeMotorista: 'João Pereira', dataInicio: '2026-12-03T08:00:00' }),
  abastecimentos: [{ data: '2026-12-02T10:00:00', odometro: 50_040 }],
  explicacao: null,
}
const ATE_AGORA: IntervaloSemRota = { ...ENTRE_ROTAS, veiculoId: 2, veiculoPlaca: 'XYZ9K87', km: 134, seguinte: null, abastecimentos: [] }
const EXPLICADO: IntervaloSemRota = { ...ENTRE_ROTAS, veiculoId: 3, veiculoPlaca: 'JKL4M56', explicacao: 'Levado à oficina' }

function montar(intervalos: IntervaloSemRota[], papel: Role = 'Admin') {
  capturar('get', '/rota', responderJson(paginado([])))
  const lista = capturar('get', '/rota/intervalos', responderJson(intervalos))
  return { ...renderizar(<RotasPage />, { rota: '/rotas', papel }), lista }
}

const abas = () => within(screen.getByRole('group', { name: 'Situação' }))

describe('IntervalosSemRota', () => {
  it('sem intervalo, a faixa não aparece', async () => {
    const { lista } = montar([])
    await waitFor(() => expect(lista).toHaveLength(1))
    expect(screen.queryByRole('button', { name: 'Ver quais' })).not.toBeInTheDocument()
  })

  it('com tudo explicado a faixa some, e a aba ainda mostra as explicações', async () => {
    const { user, lista } = montar([EXPLICADO])
    await waitFor(() => expect(lista).toHaveLength(1))
    expect(screen.queryByRole('button', { name: 'Ver quais' })).not.toBeInTheDocument()

    await user.click(abas().getByRole('button', { name: 'Km sem rota' }))
    await user.click(await screen.findByRole('button', { name: /Explicados/ }))
    expect(screen.getByText('Levado à oficina')).toBeInTheDocument()

    await user.click(abas().getByRole('button', { name: 'Todas' }))
    expect(await screen.findByText('Nenhuma rota cadastrada ainda.')).toBeInTheDocument()
  })

  it('a faixa soma só o que falta conferir, e a lista mostra as pistas', async () => {
    const { user } = montar([ATE_AGORA, ENTRE_ROTAS, EXPLICADO])
    expect(await screen.findByRole('status')).toHaveTextContent('2 intervalos para conferir, 214 km sem rota registrada.')

    await user.click(screen.getByRole('button', { name: 'Ver quais' }))
    expect(abas().getByRole('button', { name: /Km sem rota/ })).toHaveAttribute('aria-pressed', 'true')
    const itens = screen.getAllByRole('listitem').filter((i) => i.textContent?.includes('Rota anterior'))
    expect(itens).toHaveLength(2)
    expect(itens[0]).toHaveTextContent('quando a próxima rota deste veículo for aberta')
    expect(within(itens[0]).queryByRole('button')).not.toBeInTheDocument()
    expect(itens[1]).toHaveTextContent('ABC1D01 — 80 km')
    expect(itens[1]).toHaveTextContent('Carla Souza')
    expect(itens[1]).toHaveTextContent('João Pereira')
    expect(itens[1]).toHaveTextContent('com 50.040 km')
  })

  it('explicar envia o texto para a rota seguinte e o intervalo sai da lista', async () => {
    const explicar = capturar('put', '/rota/:id/intervalo', responderJson(null))
    const { user } = montar([ENTRE_ROTAS])
    await user.click(await screen.findByRole('button', { name: 'Ver quais' }))
    await user.click(screen.getByRole('button', { name: /^Explicar de ABC1D01/ }))
    expect(screen.getByLabelText('O que explica essa quilometragem?')).toHaveFocus()
    await user.type(screen.getByLabelText('O que explica essa quilometragem?'), 'Levado à oficina')
    capturar('get', '/rota/intervalos', responderJson([{ ...ENTRE_ROTAS, explicacao: 'Levado à oficina' }]))
    await user.click(screen.getByRole('button', { name: 'Salvar explicação' }))

    await waitFor(() => expect(explicar).toHaveLength(1))
    expect(explicar[0].url.pathname).toMatch(/\/rota\/2\/intervalo$/)
    expect(explicar[0].corpo).toEqual({ explicacao: 'Levado à oficina' })
    expect(await screen.findByText('Nenhum km sem rota para explicar.')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: /Explicados/ }))
    expect(screen.getByText('Levado à oficina')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /^Corrigir explicação/ })).toBeInTheDocument()
  })

  it('a recusa da API aparece e o texto continua no campo', async () => {
    capturar('put', '/rota/:id/intervalo', responderErro(422, [], 'Atualize a lista.'))
    const { user } = montar([ENTRE_ROTAS])
    await user.click(await screen.findByRole('button', { name: 'Ver quais' }))
    await user.click(screen.getByRole('button', { name: /^Explicar/ }))
    await user.type(screen.getByLabelText('O que explica essa quilometragem?'), 'Pátio')
    await user.click(screen.getByRole('button', { name: 'Salvar explicação' }))
    expect(await screen.findByText('Atualize a lista.')).toBeInTheDocument()
    expect(screen.getByLabelText('O que explica essa quilometragem?')).toHaveValue('Pátio')
  })

  it('o Operador vê, mas não explica', async () => {
    const { user } = montar([ENTRE_ROTAS], 'Operador')
    await user.click(await screen.findByRole('button', { name: 'Ver quais' }))
    expect(screen.queryByRole('button', { name: /^Explicar/ })).not.toBeInTheDocument()
  })
})
