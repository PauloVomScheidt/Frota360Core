import { screen, waitFor, within } from '@testing-library/react'
import type { UserEvent } from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { CondutorNoMomento } from '../api/types'
import { DespesasPage } from '../pages/DespesasPage'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { fabricarDespesa, fabricarResumo, fabricarRota, fabricarTipoDespesa, paginado } from '../test/fabricas'
import { renderizar } from '../test/renderizar'

const MOMENTO = '2026-11-10T14:30'
const DO_JOAO = fabricarRota({
  id: 71,
  codigoMotorista: 10,
  nomeMotorista: 'João Pereira',
  ativo: false,
  dataInicio: '2026-11-10T08:00:00',
  dataFim: '2026-11-10T18:00:00',
})
const PEDAGIO = fabricarTipoDespesa({ id: 1, nome: 'Pedágio' })
const MULTA = fabricarTipoDespesa({ id: 3, nome: 'Multa de trânsito', exigeMotorista: true })

async function buscar(user: UserEvent) {
  await user.click(await screen.findByRole('button', { name: 'Identificar condutor' }))
  const dialogo = screen.getByRole('dialog', { name: 'Identificar condutor' })
  await within(dialogo).findByRole('option', { name: 'ABC1D02 — Caminhão 2' })
  await user.selectOptions(within(dialogo).getByLabelText('Veículo'), 'ABC1D02 — Caminhão 2')
  await user.type(within(dialogo).getByLabelText('Data e hora da infração'), MOMENTO)
  await user.click(within(dialogo).getByRole('button', { name: 'Buscar' }))
  return dialogo
}

function montar(resposta: Partial<CondutorNoMomento> = {}) {
  capturar('get', '/despesa', responderJson(paginado([])))
  capturar('get', '/despesa/resumo', responderJson(fabricarResumo()))
  capturar('get', '/tipodespesa', responderJson([PEDAGIO, MULTA]))
  const consulta = capturar(
    'get',
    '/rota/condutor',
    responderJson({ situacao: 'Confirmado', rotas: [DO_JOAO], anterior: null, seguinte: null, ...resposta }),
  )
  return { ...renderizar(<DespesasPage />, { papel: 'Operador' }), consulta }
}

describe('identificar condutor (RN26)', () => {
  it('confirmado: mostra quem estava e leva os dados para a multa', async () => {
    const criar = capturar('post', '/despesa', responderJson(fabricarDespesa()))
    const { user, consulta } = montar()
    const dialogo = await buscar(user)

    expect(await within(dialogo).findByText('Condutor identificado')).toBeInTheDocument()
    expect(consulta[0].params).toEqual({ veiculoId: '2', momento: MOMENTO })
    expect(within(dialogo).getByText('10/11/2026 08:00 até 10/11/2026 18:00')).toBeInTheDocument()
    expect(within(dialogo).getByText(/30 dias/)).toBeInTheDocument()

    await user.click(within(dialogo).getByRole('button', { name: 'Lançar multa para João Pereira' }))
    const multa = screen.getByRole('dialog', { name: 'Nova despesa' })
    expect(within(multa).getByLabelText('Tipo')).toHaveDisplayValue('Multa de trânsito')
    await user.type(within(multa).getByLabelText('Valor (R$)'), '19523')
    await user.click(within(multa).getByRole('button', { name: 'Lançar' }))

    await waitFor(() => expect(criar).toHaveLength(1))
    expect(criar[0].corpo).toMatchObject({
      veiculoId: 2,
      motoristaId: 10,
      tipoDespesaId: 3,
      valor: 195.23,
      dataOcorrencia: MOMENTO,
    })
  })

  it('trocar para um tipo sem responsável não envia a data da infração', async () => {
    const criar = capturar('post', '/despesa', responderJson(fabricarDespesa()))
    const { user } = montar()
    const dialogo = await buscar(user)
    await user.click(await within(dialogo).findByRole('button', { name: /^Lançar multa/ }))
    const despesa = screen.getByRole('dialog', { name: 'Nova despesa' })
    await user.selectOptions(within(despesa).getByLabelText('Tipo'), 'Pedágio')
    expect(within(despesa).queryByLabelText(/infração/)).not.toBeInTheDocument()
    await user.type(within(despesa).getByLabelText('Valor (R$)'), '1000')
    await user.click(within(despesa).getByRole('button', { name: 'Lançar' }))
    await waitFor(() => expect(criar).toHaveLength(1))
    expect(criar[0].corpo).toMatchObject({ dataOcorrencia: null })
  })

  it('possível: lista todas as rotas e pede confirmação', async () => {
    const daCarla = fabricarRota({ id: 72, codigoMotorista: 11, nomeMotorista: 'Carla Souza', dataInicio: '2026-11-10T00:00:00' })
    const { user } = montar({ situacao: 'Possivel', rotas: [DO_JOAO, daCarla] })
    const dialogo = await buscar(user)

    expect(await within(dialogo).findByText('Condutores possíveis')).toBeInTheDocument()
    expect(within(dialogo).getAllByRole('button', { name: /^Lançar multa para/ })).toHaveLength(2)
    expect(within(dialogo).getByText('10/11/2026 até agora (rota aberta)')).toBeInTheDocument()
    expect(within(dialogo).getByText(/pode ter sido esquecida/)).toBeInTheDocument()
  })

  it('sem registro: mostra as rotas vizinhas e deixa o motorista em branco', async () => {
    const { user } = montar({ situacao: 'SemRegistro', rotas: [], anterior: DO_JOAO, seguinte: null })
    const dialogo = await buscar(user)

    expect(await within(dialogo).findByText('Nenhuma rota registrada neste horário')).toBeInTheDocument()
    expect(within(dialogo).getByText('Rota anterior')).toBeInTheDocument()
    expect(within(dialogo).queryByText('Rota seguinte')).not.toBeInTheDocument()
    await user.click(within(dialogo).getByRole('button', { name: 'Lançar multa e escolher o motorista' }))
    expect(within(screen.getByRole('dialog', { name: 'Nova despesa' })).getByLabelText('Motorista')).toHaveValue('')
  })

  it('quem deixou de ser motorista aparece, mas não vai preenchido na multa', async () => {
    const { user } = montar({ rotas: [{ ...DO_JOAO, codigoMotorista: 99, nomeMotorista: 'Ex-motorista' }] })
    const dialogo = await buscar(user)
    await user.click(await within(dialogo).findByRole('button', { name: 'Lançar multa para Ex-motorista' }))
    expect(within(screen.getByRole('dialog', { name: 'Nova despesa' })).getByLabelText('Motorista')).toHaveValue('')
  })

  it('mudar o veículo descarta o resultado; um erro da API aparece literal', async () => {
    const { user } = montar()
    const dialogo = await buscar(user)
    await within(dialogo).findByText('Condutor identificado')
    await user.selectOptions(within(dialogo).getByLabelText('Veículo'), 'ABC1D01 — Caminhão 1')
    expect(within(dialogo).queryByText('Condutor identificado')).not.toBeInTheDocument()

    capturar('get', '/rota/condutor', responderErro(422, ['Veículo 1 não encontrado.']))
    await user.click(within(dialogo).getByRole('button', { name: 'Buscar' }))
    expect(await within(dialogo).findByText('Veículo 1 não encontrado.')).toBeInTheDocument()
  })
})
