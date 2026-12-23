import { describe, expect, it } from 'vitest'
import { fabricarDocumento } from '../test/fabricas'
import { donoDoDocumento, nomeDoDocumento, prazoDoDocumento } from './documento'

describe('documento', () => {
  it.each([
    [-12, 'venceu há 12 dias'],
    [-1, 'venceu ontem'],
    [0, 'vence hoje'],
    [1, 'vence amanhã'],
    [30, 'vence em 30 dias'],
  ])('prazo de %i dias: "%s"', (dias, texto) => {
    expect(prazoDoDocumento(dias)).toBe(texto)
  })

  it('"Outro" se chama pela descrição; os demais, pelo tipo', () => {
    expect(nomeDoDocumento(fabricarDocumento({ tipo: 'Outro', descricao: 'Tacógrafo' }))).toBe('Tacógrafo')
    expect(nomeDoDocumento(fabricarDocumento({ tipo: 'Seguro', descricao: 'Porto' }))).toBe('Seguro')
  })

  it('o dono é o motorista ou o veículo', () => {
    expect(donoDoDocumento(fabricarDocumento({ veiculoPlaca: 'ABC1D01', veiculoNome: 'Caminhão 1' }))).toBe('ABC1D01 — Caminhão 1')
    expect(donoDoDocumento(fabricarDocumento({ tipo: 'Cnh', motoristaNome: 'Ana' }))).toBe('Ana')
  })
})
