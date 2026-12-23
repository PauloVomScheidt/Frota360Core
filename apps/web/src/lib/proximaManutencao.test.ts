import { describe, expect, it } from 'vitest'
import { descreverIntervalo, diaSeguinte, somarMeses } from './proximaManutencao'

describe('somarMeses', () => {
  it.each([
    ['2026-03-12', 6, '2026-09-12'],
    ['2026-08-31', 6, '2027-02-28'],
    ['2027-08-31', 6, '2028-02-29'],
    ['2026-12-31', 12, '2027-12-31'],
    ['2026-10-31', 1, '2026-11-30'],
    ['', 6, ''],
  ])('%s + %i = %s', (data, meses, esperado) => expect(somarMeses(data, meses)).toBe(esperado))
})

it('diaSeguinte vira o mês e o ano', () => {
  expect(diaSeguinte('2026-12-31')).toBe('2027-01-01')
  expect(diaSeguinte('')).toBeUndefined()
})

describe('descreverIntervalo', () => {
  it.each([
    [10_000, 6, '10.000 km ou 6 meses'],
    [null, 1, '1 mês'],
    [5_000, null, '5.000 km'],
    [null, null, null],
  ])('%s km, %s meses', (intervaloKm, intervaloMeses, esperado) =>
    expect(descreverIntervalo({ intervaloKm, intervaloMeses })).toBe(esperado),
  )
})
