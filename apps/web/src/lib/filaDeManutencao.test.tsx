import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { capturar, responderJson } from '../test/capturar'
import { fabricarManutencao, paginado } from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { useFilaDeManutencao } from './filaDeManutencao'

function Fila({ veiculoId }: { veiculoId?: number }) {
  const { itens, contagens, incompleta } = useFilaDeManutencao(veiculoId)
  return (
    <output>
      {itens.map((m) => m.id).join(',')} | {contagens.atrasada}/{contagens.vencendo}/{contagens.emDia} | {String(incompleta)}
    </output>
  )
}

const EM_DIA = fabricarManutencao({ id: 1, veiculoId: 1, atrasada: false, kmRestantes: 9000 })
const URGENTE = fabricarManutencao({ id: 2, veiculoId: 2, atrasada: true, kmRestantes: -50 })

describe('useFilaDeManutencao', () => {
  it('acima do teto da página, traz as urgentes que o servidor deixou de fora', async () => {
    capturar('get', '/manutencao', responderJson(paginado([EM_DIA], 1, 100, 130)))
    capturar('get', '/manutencao/resumo', responderJson({ atrasadas: 1, vencendo: 4, urgentes: [URGENTE] }))
    renderizar(<Fila />, { papel: 'Admin' })
    expect(await screen.findByText('2,1 | 1/4/125 | true')).toBeInTheDocument()
  })

  it('com filtro de veículo, conta o que veio e ignora as urgentes dos outros', async () => {
    capturar('get', '/manutencao', responderJson(paginado([EM_DIA])))
    capturar('get', '/manutencao/resumo', responderJson({ atrasadas: 1, vencendo: 4, urgentes: [URGENTE] }))
    renderizar(<Fila veiculoId={1} />, { papel: 'Admin' })
    expect(await screen.findByText('1 | 0/0/1 | false')).toBeInTheDocument()
  })
})
