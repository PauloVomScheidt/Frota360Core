import { describe, expect, it } from 'vitest'
import { preverManutencao } from './previsaoDeManutencao'

const HOJE = '2026-12-23'
const DEZ_MIL = { intervaloKm: 10_000, intervaloMeses: null }

describe('preverManutencao — quilometragem', () => {
  it.each([
    [9_999, '10000'],
    [10_000, '10000'],
    [10_001, '20000'],
    [0, '10000'],
  ])('sem histórico, aos %i km sugere o próximo múltiplo: %s', (atual, esperado) => {
    expect(preverManutencao(atual, DEZ_MIL, null, HOJE).quilometragemPrevista).toBe(esperado)
  })

  it('com histórico, conta da última execução, mesmo que já esteja vencida', () => {
    const ultima = { quilometragemRealizada: 10_300, dataRealizacao: '2026-03-12T00:00:00' }
    expect(preverManutencao(15_000, DEZ_MIL, ultima, HOJE).quilometragemPrevista).toBe('20300')
    expect(preverManutencao(25_000, DEZ_MIL, ultima, HOJE).quilometragemPrevista).toBe('20300')
  })
})

describe('preverManutencao — prazo', () => {
  const SEIS_MESES = { intervaloKm: null, intervaloMeses: 6 }

  it.each([
    ['sem histórico, de hoje', null, '2027-06-23'],
    ['com histórico, da última', '2026-10-01T00:00:00', '2027-04-01'],
    ['prazo já passado vira hoje', '2026-01-10T00:00:00', HOJE],
  ])('%s', (_, dataRealizacao, esperado) => {
    const ultima = dataRealizacao ? { quilometragemRealizada: 1, dataRealizacao } : null
    expect(preverManutencao(9_999, SEIS_MESES, ultima, HOJE)).toMatchObject({
      quilometragemPrevista: '',
      dataPrevista: esperado,
    })
  })
})

it('tipo sem intervalo não sugere nada', () => {
  expect(preverManutencao(9_999, { intervaloKm: null, intervaloMeses: null }, null, HOJE)).toEqual({
    quilometragemPrevista: '',
    dataPrevista: '',
    origem: '',
  })
})
