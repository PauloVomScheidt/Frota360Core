import { describe, expect, it } from 'vitest'
import { fabricarManutencao } from '../test/fabricas'
import { kmOuNulo, previstaPara, vencimentoExigido } from './vencimento'

describe('vencimentoExigido', () => {
  it.each([
    ['só meses', null, 24, '', '', { km: false, prazo: true, kmOpcional: true, prazoOpcional: false }],
    ['só km', 10_000, null, '', '', { km: true, prazo: false, kmOpcional: false, prazoOpcional: true }],
    ['km e meses', 10_000, 6, '60000', '2027-01-01', { km: true, prazo: true, kmOpcional: false, prazoOpcional: false }],
    ['nenhum, vazio', null, null, '', '', { km: true, prazo: true, kmOpcional: false, prazoOpcional: false }],
    ['nenhum, com km', null, null, '60000', '', { km: true, prazo: false, kmOpcional: false, prazoOpcional: false }],
    ['nenhum, com prazo', null, null, '', '2027-01-01', { km: false, prazo: true, kmOpcional: false, prazoOpcional: false }],
  ])('%s', (_, intervaloKm, intervaloMeses, quilometragemPrevista, dataPrevista, esperado) => {
    expect(vencimentoExigido({ intervaloKm, intervaloMeses }, { quilometragemPrevista, dataPrevista })).toMatchObject(esperado)
  })
})

it('campo de km vazio vira nulo, não zero', () => {
  expect(kmOuNulo('')).toBeNull()
  expect(kmOuNulo(undefined)).toBeNull()
  expect(kmOuNulo('60000')).toBe(60_000)
})

it('previstaPara usa o prazo quando não há km', () => {
  expect(previstaPara(fabricarManutencao({ quilometragemPrevista: 60_000 }))).toBe('aos 60.000 km')
  expect(previstaPara(fabricarManutencao({ quilometragemPrevista: null, dataPrevista: '2028-01-03T00:00:00' }))).toBe('até 03/01/2028')
})
