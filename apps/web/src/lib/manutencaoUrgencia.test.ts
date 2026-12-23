import { describe, expect, it } from 'vitest'
import { fabricarManutencao, fabricarRota } from '../test/fabricas'
import { detalheDaManutencao, ordenarPorUrgencia, progressoDaManutencao, vencemNoMeioDaRota } from './manutencao'
import { rotuloDoTrecho } from './periodo'

const pendente = (kmRestantes: number | null, extra = {}) =>
  fabricarManutencao({ status: 'Pendente', atrasada: false, kmRestantes, ...extra })

describe('detalheDaManutencao', () => {
  it.each([
    [pendente(300), 'faltam 300 km'],
    [pendente(-20, { atrasada: true }), '20 km em atraso'],
    [pendente(0, { atrasada: true }), 'chegou ao km previsto'],
    [pendente(300, { atrasada: true, dataPrevista: '2026-11-05T00:00:00' }), 'prazo venceu em 05/11/2026'],
    [pendente(8000, { diasRestantes: 1 }), 'vence amanhã'],
    [pendente(8000, { diasRestantes: 12 }), 'vence em 12 dias'],
    [pendente(100, { diasRestantes: 12 }), 'faltam 100 km'],
    [pendente(8000, { diasRestantes: 40 }), 'faltam 8.000 km'],
    [pendente(null, { diasRestantes: 40 }), 'vence em 40 dias'],
    [pendente(null, { atrasada: true, dataPrevista: '2026-11-05T00:00:00' }), 'prazo venceu em 05/11/2026'],
  ])('%#', (m, esperado) => expect(detalheDaManutencao(m)).toBe(esperado))
})

describe('progressoDaManutencao', () => {
  it('é a parte já rodada do intervalo do tipo', () => {
    expect(progressoDaManutencao(pendente(2500), { intervaloKm: 10_000 })).toBe(75)
    expect(progressoDaManutencao(pendente(2500), { intervaloKm: 5000 })).toBe(50)
  })

  it('com prazo, vale o que estiver mais adiantado', () => {
    expect(progressoDaManutencao(pendente(9000, { diasRestantes: 18 }), { intervaloKm: 10_000, intervaloMeses: 6 })).toBe(90)
    expect(progressoDaManutencao(pendente(1000, { diasRestantes: 90 }), { intervaloKm: 10_000, intervaloMeses: 6 })).toBe(90)
  })

  it('sem km previsto, segue só o prazo', () => {
    expect(progressoDaManutencao(pendente(null, { diasRestantes: 180 }), { intervaloMeses: 24 })).toBe(75)
  })

  it('atrasada enche a barra, mesmo com km sobrando, e recém-agendada não some', () => {
    expect(progressoDaManutencao(pendente(3000, { atrasada: true }), { intervaloKm: 10_000 })).toBe(100)
    expect(progressoDaManutencao(pendente(12_000), { intervaloKm: 10_000 })).toBe(3)
  })
})

it('ordenarPorUrgencia põe as atrasadas na frente, inclusive a vencida só pela data', () => {
  const lista = [pendente(100, { id: 1 }), pendente(900, { id: 2, atrasada: true }), pendente(-50, { id: 3, atrasada: true })]
  expect(ordenarPorUrgencia(lista).map((m) => m.id)).toEqual([3, 2, 1])
})

it('ordenarPorUrgencia compara km e prazo na mesma escala, e a em dia fica por último', () => {
  const lista = [
    pendente(600, { id: 1 }),
    pendente(250, { id: 2 }),
    pendente(8000, { id: 3, diasRestantes: 14 }),
    pendente(8000, { id: 4, diasRestantes: 1 }),
    pendente(8000, { id: 5, diasRestantes: 0, atrasada: true }),
  ]
  expect(ordenarPorUrgencia(lista).map((m) => m.id)).toEqual([5, 4, 2, 3, 1])
})

describe('vencemNoMeioDaRota', () => {
  const rota = fabricarRota({ codigoVeiculo: 1, dataCalculoRota: '2026-11-12T00:00:00', distanciaMetros: 130_000 })

  it('compara o km que falta com a distância do traçado', () => {
    expect(vencemNoMeioDaRota([rota], [pendente(100, { veiculoId: 1 })])).toHaveLength(1)
    expect(vencemNoMeioDaRota([rota], [pendente(131, { veiculoId: 1 })])).toHaveLength(0)
    expect(vencemNoMeioDaRota([rota], [pendente(100, { veiculoId: 2 })])).toHaveLength(0)
  })

  it('sem traçado não há distância para comparar', () => {
    expect(vencemNoMeioDaRota([{ ...rota, dataCalculoRota: null }], [pendente(100, { veiculoId: 1 })])).toHaveLength(0)
  })
})

it('rotuloDoTrecho escreve o trecho do mês', () => {
  expect(rotuloDoTrecho({ de: '2026-10-01', ate: '2026-10-12' })).toBe('1 a 12 de out.')
})
