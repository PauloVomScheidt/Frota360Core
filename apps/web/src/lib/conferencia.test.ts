import { describe, expect, it } from 'vitest'
import { destinoDaConferencia } from './conferencia'

describe('destinoDaConferencia', () => {
  it.each([
    ['PoucosAbastecimentos', '/abastecimentos?veiculo=3&de=2026-11-01'],
    ['VeiculoSemAbastecimento', '/abastecimentos?veiculo=3&de=2026-11-01'],
    ['KmSemRota', '/rotas?aba=semRota'],
  ] as const)('%s leva a %s', (tipo, para) => {
    expect(destinoDaConferencia(tipo, { veiculoId: 3, de: '2026-11-01' })?.para).toBe(para)
  })

  it('sem recorte o endereço fica limpo', () => {
    expect(destinoDaConferencia('VeiculoSemAbastecimento', {})?.para).toBe('/abastecimentos')
  })

  it.each(['ManutencaoSemPrevisao', 'CombustivelEmUmPosto'] as const)('%s só informa', (tipo) => {
    expect(destinoDaConferencia(tipo, {})).toBeNull()
  })
})
