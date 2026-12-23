import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Role } from '../api/types'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { fabricarDocumento } from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { DocumentosPage } from './DocumentosPage'

const LICENCIAMENTO = fabricarDocumento({ id: 1, veiculoId: 1, veiculoNome: 'Caminhão 1', veiculoPlaca: 'ABC1D01', situacao: 'Vencido', diasRestantes: -2 })
const CNH = fabricarDocumento({ id: 2, tipo: 'Cnh', motoristaId: 10, motoristaNome: 'João Pereira' })
const SEGURO = fabricarDocumento({ id: 3, tipo: 'Seguro', descricao: 'Seguro da carga', veiculoId: 2, veiculoNome: 'Caminhão 2', veiculoPlaca: 'ABC1D02', situacao: 'EmDia', diasRestantes: 200 })

function montar(papel: Role = 'Supervisor', documentos = [LICENCIAMENTO, CNH, SEGURO]) {
  const lista = capturar('get', '/documento', responderJson(documentos))
  return { ...renderizar(<DocumentosPage />, { papel }), lista }
}

async function abrirCadastro(user: ReturnType<typeof renderizar>['user']) {
  await user.click(await screen.findByRole('button', { name: 'Novo documento' }))
  return within(screen.getByRole('dialog', { name: 'Novo documento' }))
}

describe('DocumentosPage — lista', () => {
  it('mostra dono, prazo e situação, e filtra por situação', async () => {
    const { user } = montar()
    const linha = await screen.findByRole('row', { name: /ABC1D01/ })
    expect(linha).toHaveTextContent('venceu há 2 dias')
    expect(linha).toHaveTextContent('Vencido')
    expect(screen.getByRole('row', { name: /ABC1D02/ })).toHaveTextContent('Seguro da carga')

    await user.click(screen.getByRole('button', { name: /^Vencendo/ }))
    expect(screen.getByRole('row', { name: /João Pereira/ })).toBeInTheDocument()
    expect(screen.queryByRole('row', { name: /ABC1D01/ })).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: /^Sem aviso/ }))
    expect(screen.getByText('Nenhum documento nesta situação.')).toBeInTheDocument()
  })

  it('o Operador só consulta', async () => {
    montar('Operador')
    await screen.findByRole('row', { name: /ABC1D01/ })
    expect(screen.queryByRole('button', { name: 'Novo documento' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Renovar|Excluir/ })).not.toBeInTheDocument()
  })
})

describe('DocumentosPage — cadastrar', () => {
  it('licenciamento é do veículo e não pede descrição', async () => {
    const criar = capturar('post', '/documento', responderJson(LICENCIAMENTO))
    const { user, lista } = montar()
    const dialogo = await abrirCadastro(user)
    expect(dialogo.queryByLabelText(/Descrição|Qual documento/)).not.toBeInTheDocument()
    await dialogo.findByRole('option', { name: 'ABC1D02 — Caminhão 2' })
    await user.selectOptions(dialogo.getByLabelText('Veículo'), 'ABC1D02 — Caminhão 2')
    await user.type(dialogo.getByLabelText('Vencimento'), '2027-03-31')
    await user.click(dialogo.getByRole('button', { name: 'Cadastrar' }))

    await waitFor(() => expect(lista).toHaveLength(2))
    expect(criar[0].corpo).toEqual({
      tipo: 'Licenciamento', veiculoId: 2, motoristaId: null, descricao: null, dataVencimento: '2027-03-31',
    })
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('CNH é do motorista; o erro da API aparece literal', async () => {
    const mensagem = 'Este motorista já tem a CNH cadastrada.'
    const criar = capturar('post', '/documento', responderErro(422, [mensagem]))
    const { user } = montar()
    const dialogo = await abrirCadastro(user)
    await user.selectOptions(dialogo.getByLabelText('Documento'), 'CNH')
    expect(dialogo.queryByLabelText('Veículo')).not.toBeInTheDocument()
    await dialogo.findByRole('option', { name: 'João Pereira' })
    await user.selectOptions(dialogo.getByLabelText('Motorista'), 'João Pereira')
    await user.type(dialogo.getByLabelText('Vencimento'), '2027-03-31')
    await user.click(dialogo.getByRole('button', { name: 'Cadastrar' }))

    expect(await dialogo.findByText(mensagem)).toBeInTheDocument()
    expect(criar[0].corpo).toMatchObject({ tipo: 'Cnh', veiculoId: null, motoristaId: 10 })
  })

  it('"Outro" pergunta de quem é e qual documento', async () => {
    const criar = capturar('post', '/documento', responderJson(CNH))
    const { user } = montar()
    const dialogo = await abrirCadastro(user)
    await user.selectOptions(dialogo.getByLabelText('Documento'), 'Outro')
    await user.selectOptions(dialogo.getByLabelText('Pertence a'), 'Um motorista')
    await dialogo.findByRole('option', { name: 'Carla Souza' })
    await user.selectOptions(dialogo.getByLabelText('Motorista'), 'Carla Souza')
    await user.type(dialogo.getByLabelText('Qual documento'), 'Curso MOPP')
    await user.type(dialogo.getByLabelText('Vencimento'), '2027-03-31')
    await user.click(dialogo.getByRole('button', { name: 'Cadastrar' }))

    await waitFor(() => expect(criar).toHaveLength(1))
    expect(criar[0].corpo).toMatchObject({ tipo: 'Outro', motoristaId: 11, veiculoId: null, descricao: 'Curso MOPP' })
  })
})

describe('DocumentosPage — renovar e excluir', () => {
  it('renovar troca só a data e mantém a descrição', async () => {
    const atualizar = capturar('put', '/documento/3', responderJson(SEGURO))
    const { user } = montar()
    await user.click(await screen.findByRole('button', { name: /^Renovar Seguro/ }))
    const dialogo = within(screen.getByRole('dialog', { name: 'Renovar documento' }))
    const vencimento = dialogo.getByLabelText('Novo vencimento')
    expect(vencimento).toHaveValue('2026-12-10')
    await user.clear(vencimento)
    await user.type(vencimento, '2027-12-10')
    await user.click(dialogo.getByRole('button', { name: 'Salvar' }))

    await waitFor(() => expect(atualizar).toHaveLength(1))
    expect(atualizar[0].corpo).toEqual({ descricao: 'Seguro da carga', dataVencimento: '2027-12-10' })
  })

  it('excluir pede confirmação', async () => {
    const excluir = capturar('delete', '/documento/2')
    const { user, lista } = montar()
    await user.click(await screen.findByRole('button', { name: /^Excluir CNH/ }))
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Excluir' }))
    await waitFor(() => expect(excluir).toHaveLength(1))
    await waitFor(() => expect(lista).toHaveLength(2))
  })
})
