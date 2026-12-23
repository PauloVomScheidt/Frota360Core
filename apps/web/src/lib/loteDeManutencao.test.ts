import { describe, expect, it } from 'vitest'
import { dividirNota } from './loteDeManutencao'

describe('dividirNota', () => {
  it.each([
    ['1000', 3, [333.34, 333.33, 333.33]],
    ['0.02', 3, [0.01, 0.01, 0]],
    ['1200', 2, [600, 600]],
    ['', 2, []],
    ['100', 0, []],
  ])('%s entre %i', (total, partes, esperado) => {
    expect(dividirNota(total, partes)).toEqual(esperado)
  })
})
