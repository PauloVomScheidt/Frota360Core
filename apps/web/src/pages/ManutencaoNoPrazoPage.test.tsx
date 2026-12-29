import { screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ManutencaoMedida, ManutencaoNoPrazoResponse } from '../api/types'
import { capturar, responderJson } from '../test/capturar'
import { renderizar } from '../test/renderizar'
import { ManutencaoNoPrazoPage } from './ManutencaoNoPrazoPage'

const medida = (id: number, sobrescrita: Partial<ManutencaoMedida>): ManutencaoMedida => ({
  id,
  veiculoId: id,
  veiculoNome: `Caminhão ${id}`,
  veiculoPlaca: `ABC1D0${id}`,
  tipoManutencaoNome: 'Troca de óleo',
  situacao: 'NoPrazo',
  quilometragemPrevista: 10_000,
  dataPrevista: null,
  quilometragem: 9_800,
  dataRealizacao: '2026-12-10T10:00:00',
  ...sobrescrita,
})

const DADOS: ManutencaoNoPrazoResponse = {
  ano: 2026,
  mes: 12,
  meta: 90,
  pontosAConferir: [],
  noPrazo: 1,
  total: 3,
  percentual: 33.3,
  percentualMesAnterior: 85.7,
  manutencoes: [
    medida(1, { situacao: 'Atrasada', quilometragem: 10_400, dataRealizacao: null }),
    medida(2, { situacao: 'ForaDoPrazo', quilometragem: 10_100 }),
    medida(3, {}),
  ],
}

function montar(dados: Partial<ManutencaoNoPrazoResponse> = {}) {
  const consultas = capturar('get', '/indicador/manutencao', responderJson({ ...DADOS, ...dados }))
  return { ...renderizar(<ManutencaoNoPrazoPage />, { rota: '/indicadores/manutencao', papel: 'Operador' }), consultas }
}

const coluna = (nome: string) => screen.findByRole('group', { name: nome })

describe('ManutencaoNoPrazoPage', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 11, 29, 10, 0))
  })
  afterEach(() => vi.useRealTimers())

  it('mostra o percentual, a conta, a meta e o mês anterior', async () => {
    const { consultas } = montar()
    await waitFor(async () => expect(await coluna('Resultado')).toHaveTextContent('33,3%'))
    expect(await coluna('Resultado')).toHaveTextContent('1 de 3 no prazo')
    expect(await coluna('Meta mínima')).toHaveTextContent('90%fora da meta')
    expect(await coluna('Mês anterior')).toHaveTextContent('85,7%Novembro de 2026')
    expect(Object.fromEntries(consultas[0].url.searchParams)).toEqual({ ano: '2026', mes: '12' })
  })

  it('sem dado mostra travessão, nunca zero', async () => {
    montar({ percentual: null, percentualMesAnterior: null, noPrazo: 0, total: 0, manutencoes: [] })
    await screen.findByText('nenhuma manutenção para medir neste mês')
    expect(await coluna('Resultado')).toHaveTextContent('—')
    expect(await coluna('Mês anterior')).toHaveTextContent('—')
    expect(screen.queryByText('0%')).not.toBeInTheDocument()
  })

  it('a lista mostra os registros da conta e filtra pela situação', async () => {
    const { user } = montar()
    const atrasada = await screen.findByRole('row', { name: /Caminhão 1/ })
    expect(atrasada).toHaveTextContent('não feita no mês, veículo com 10.400 km')
    expect(screen.getByRole('row', { name: /Caminhão 3/ })).toHaveTextContent('9.800 km · 10/12/2026')

    const filtro = within(screen.getByRole('group', { name: 'Situação' }))
    await user.click(filtro.getByRole('button', { name: /Fora do prazo/ }))
    expect(screen.getByRole('row', { name: /Caminhão 2/ })).toBeInTheDocument()
    expect(screen.queryByRole('row', { name: /Caminhão 1/ })).not.toBeInTheDocument()
  })

  it('trocar o mês consulta o mês escolhido, inclusive na virada do ano', async () => {
    const { user, consultas } = montar()
    await user.selectOptions(await screen.findByLabelText('Mês'), 'Janeiro de 2026')
    await waitFor(() => expect(consultas).toHaveLength(2))
    expect(Object.fromEntries(consultas[1].url.searchParams)).toEqual({ ano: '2026', mes: '1' })
    expect(await coluna('Mês anterior')).toHaveTextContent('Dezembro de 2025')
  })

  it('abre no mês da URL e volta ao painel no mesmo mês', async () => {
    const consultas = capturar('get', '/indicador/manutencao', responderJson(DADOS))
    renderizar(<ManutencaoNoPrazoPage />, { rota: '/indicadores/manutencao?mes=2026-10', papel: 'Admin' })
    await screen.findByText('1 de 3 no prazo')
    expect(consultas[0].url.searchParams.get('mes')).toBe('10')
    expect(screen.getByRole('link', { name: 'Todos os indicadores' })).toHaveAttribute('href', '/indicadores?mes=2026-10')
  })
})
