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
  ])('%#', (m, esperado) => expect(detalheDaManutencao(m)).toBe(esperado))
})

describe('progressoDaManutencao', () => {
  it('é a parte já rodada do intervalo do tipo', () => {
    expect(progressoDaManutencao(pendente(2500), 10_000)).toBe(75)
    expect(progressoDaManutencao(pendente(2500), 5000)).toBe(50)
  })

  it('atrasada enche a barra, mesmo com km sobrando, e recém-agendada não some', () => {
    expect(progressoDaManutencao(pendente(3000, { atrasada: true }), 10_000)).toBe(100)
    expect(progressoDaManutencao(pendente(12_000), 10_000)).toBe(3)
  })
})

it('ordenarPorUrgencia põe as atrasadas na frente, inclusive a vencida só pela data', () => {
  const lista = [pendente(100, { id: 1 }), pendente(900, { id: 2, atrasada: true }), pendente(-50, { id: 3, atrasada: true })]
  expect(ordenarPorUrgencia(lista).map((m) => m.id)).toEqual([3, 2, 1])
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
