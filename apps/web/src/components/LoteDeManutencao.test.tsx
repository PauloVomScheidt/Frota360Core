import { screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { fabricarTipoManutencao, fabricarVeiculo } from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { LoteDeManutencao } from './LoteDeManutencao'

const PNEUS = fabricarTipoManutencao({ id: 5, nome: 'Troca de pneus', intervaloKm: 40_000, intervaloMeses: null })
const BATERIA = fabricarTipoManutencao({ id: 6, nome: 'Bateria', intervaloKm: null, intervaloMeses: 24 })
const VEICULOS = [
  fabricarVeiculo({ id: 1, placa: 'AAA1A01', quilometragem: 50_000 }),
  fabricarVeiculo({ id: 2, placa: 'BBB1B02', quilometragem: 90_000 }),
  fabricarVeiculo({ id: 3, placa: 'CCC1C03', quilometragem: 10_000 }),
]
const PREVIA = [
  { veiculoId: 1, ultima: { quilometragemRealizada: 30_000, dataRealizacao: '2026-01-10T00:00:00' }, pendentes: [] },
  { veiculoId: 2, ultima: null, pendentes: [{ id: 77, quilometragemPrevista: 95_000, dataPrevista: null }] },
  { veiculoId: 3, ultima: null, pendentes: [] },
]

async function montar(tipo = 'Troca de pneus') {
  capturar('get', '/manutencao/lote/previa', responderJson(PREVIA))
  const agendadas = capturar('post', '/manutencao/lote', responderJson({ quantidade: 2, proximasAgendadas: 0 }))
  const feitas = capturar('post', '/manutencao/lote/realizadas', responderJson({ quantidade: 3, proximasAgendadas: 3 }))
  const onFechar = vi.fn()
  const { user } = renderizar(<LoteDeManutencao tipos={[PNEUS, BATERIA]} veiculos={VEICULOS} onFechar={onFechar} />, { papel: 'Admin' })
  const escolherTipo = async () => {
    const select = screen.getByLabelText('Tipo')
    await user.selectOptions(select, within(select).getByRole('option', { name: new RegExp(tipo) }))
    await screen.findByText('AAA1A01')
  }
  return { user, agendadas, feitas, onFechar, escolherTipo }
}

const km = (placa: string) => screen.getByLabelText(new RegExp(`^Km .* de ${placa}$`))
const caixa = (nome: RegExp | string) => screen.getByRole('checkbox', { name: nome })

beforeEach(() => vi.useFakeTimers({ toFake: ['Date'], now: new Date('2026-12-23T12:00:00') }))
afterEach(() => vi.useRealTimers())

describe('LoteDeManutencao — vai ser feita', () => {
  it('sugere o km de cada veículo e deixa fora do "todos" quem já tem a manutenção agendada', async () => {
    const { user, agendadas, onFechar, escolherTipo } = await montar()
    await escolherTipo()
    expect(screen.getByText('Já agendada aos 95.000 km')).toBeInTheDocument()

    await user.click(caixa('Selecionar todos'))
    expect(caixa(/BBB1B02/)).not.toBeChecked()
    expect(km('AAA1A01')).toHaveValue(70_000)
    expect(km('CCC1C03')).toHaveValue(40_000)

    await user.click(screen.getByRole('button', { name: 'Agendar 2' }))
    await waitFor(() => expect(onFechar).toHaveBeenCalled())
    expect(agendadas[0].corpo).toEqual({
      tipoManutencaoId: 5,
      dataPrevista: null,
      observacao: null,
      itens: [
        { veiculoId: 1, quilometragemPrevista: 70_000 },
        { veiculoId: 3, quilometragemPrevista: 40_000 },
      ],
    })
  })

  it('tipo que vence por tempo exige o prazo e libera o km', async () => {
    const { user, escolherTipo } = await montar('Bateria')
    await escolherTipo()
    await user.click(caixa(/AAA1A01/))
    expect(screen.getByLabelText('Prazo')).toBeRequired()
    expect(km('AAA1A01')).not.toBeRequired()
  })

  it('sem veículo selecionado não envia nada', async () => {
    const { user, agendadas, escolherTipo } = await montar()
    await escolherTipo()
    await user.click(screen.getByRole('button', { name: 'Agendar' }))
    expect(await screen.findByText('Selecione ao menos um veículo.')).toBeInTheDocument()
    expect(agendadas).toHaveLength(0)
  })

  it('a recusa da API aparece com a placa e mantém o lote aberto', async () => {
    const { user, onFechar, escolherTipo } = await montar()
    capturar('post', '/manutencao/lote', responderErro(422, ['AAA1A01: já existe.']))
    await escolherTipo()
    await user.click(caixa(/AAA1A01/))
    await user.click(screen.getByRole('button', { name: 'Agendar 1' }))
    expect(await screen.findByText('AAA1A01: já existe.')).toBeInTheDocument()
    expect(onFechar).not.toHaveBeenCalled()
  })
})

describe('LoteDeManutencao — já foi feita', () => {
  it('divide a nota, conclui a agendada e agenda a próxima de cada um', async () => {
    const { user, feitas, onFechar, escolherTipo } = await montar()
    await user.click(screen.getByRole('button', { name: 'Já foi feita' }))
    await escolherTipo()
    await user.click(caixa('Selecionar todos'))
    await user.type(screen.getByLabelText('Valor total da nota (opcional)'), '100000')
    expect(screen.getByRole('row', { name: /AAA1A01/ })).toHaveTextContent('333,34')
    expect(screen.getByRole('row', { name: /BBB1B02/ })).toHaveTextContent('333,33')
    expect(caixa('Concluir a agendada aos 95.000 km')).toBeChecked()

    await user.click(screen.getByRole('button', { name: 'Registrar 3' }))
    await waitFor(() => expect(onFechar).toHaveBeenCalled())
    expect(feitas[0].corpo).toEqual({
      tipoManutencaoId: 5,
      dataRealizacao: '2026-12-23',
      valorTotal: 1000,
      observacao: null,
      itens: [
        { veiculoId: 1, quilometragemRealizada: 50_000, manutencaoId: null, proxima: { quilometragemPrevista: 90_000, dataPrevista: null } },
        { veiculoId: 2, quilometragemRealizada: 90_000, manutencaoId: 77, proxima: { quilometragemPrevista: 130_000, dataPrevista: null } },
        { veiculoId: 3, quilometragemRealizada: 10_000, manutencaoId: null, proxima: { quilometragemPrevista: 50_000, dataPrevista: null } },
      ],
    })
  })

  it('em data passada o km vem vazio e obrigatório', async () => {
    const { user, escolherTipo } = await montar()
    await user.click(screen.getByRole('button', { name: 'Já foi feita' }))
    await escolherTipo()
    await user.click(caixa(/AAA1A01/))
    expect(km('AAA1A01')).toHaveValue(50_000)

    await user.clear(screen.getByLabelText('Data da realização'))
    await user.type(screen.getByLabelText('Data da realização'), '2026-11-10')
    expect(km('AAA1A01')).toHaveValue(null)
    expect(km('AAA1A01')).toBeRequired()
  })

  it('mantendo a agendada, não conclui nem agenda outra', async () => {
    const { user, feitas, onFechar, escolherTipo } = await montar()
    await user.click(screen.getByRole('button', { name: 'Já foi feita' }))
    await escolherTipo()
    await user.click(caixa(/BBB1B02/))
    await user.click(caixa(/Concluir a agendada/))
    await user.click(screen.getByRole('button', { name: 'Registrar 1' }))
    await waitFor(() => expect(onFechar).toHaveBeenCalled())
    expect(feitas[0].corpo).toMatchObject({ valorTotal: null, itens: [{ veiculoId: 2, manutencaoId: null, proxima: null }] })
  })
})
