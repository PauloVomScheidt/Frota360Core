import { screen, waitFor, within } from '@testing-library/react'
import type { UserEvent } from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { Role, VeiculoResponse } from '../api/types'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { fabricarManutencao, fabricarVeiculo, paginado } from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { VeiculosPage } from './VeiculosPage'

const BAU = fabricarVeiculo({
  id: 1,
  nomeVeiculo: 'Caminhão Baú',
  marcaVeiculo: 'Volvo',
  placa: 'ABC1D01',
  quilometragem: 50_000,
  emRota: true,
  ultimoMotorista: 'João Pereira',
  dataUltimaViagem: '2026-11-10T00:00:00',
  ano: 2019,
  capacidadeTanque: 300,
  categoriaVeiculoId: 1,
  categoriaNome: 'Caminhão pesado',
})
const TRUCK = fabricarVeiculo({ id: 2, nomeVeiculo: 'Truck', marcaVeiculo: 'Scania', placa: 'XYZ9K88', emRota: false })

function montar(papel: Role = 'Admin', veiculos: VeiculoResponse[] = [BAU, TRUCK]) {
  const lista = capturar('get', '/veiculo', responderJson(veiculos))
  return { ...renderizar(<VeiculosPage />, { rota: '/veiculos', papel }), lista }
}

const linha = (texto: string) => screen.findByRole('row', { name: new RegExp(texto) })

async function preencher(user: UserEvent, dialogo: HTMLElement) {
  await user.type(within(dialogo).getByLabelText('Nome do veículo'), 'Van')
  await user.type(within(dialogo).getByLabelText('Marca'), 'Fiat')
  await user.type(within(dialogo).getByLabelText('Placa'), 'qwe1r23')
  await user.type(within(dialogo).getByLabelText('Quilometragem'), '1200')
  await user.type(within(dialogo).getByLabelText('Capacidade do tanque (L)'), '80')
  await user.type(within(dialogo).getByLabelText('Ano do modelo'), '2022')
  await within(dialogo).findByRole('option', { name: 'Van e furgão' })
  await user.selectOptions(within(dialogo).getByLabelText('Categoria'), 'Van e furgão')
}

describe('VeiculosPage — listagem', () => {
  it('mostra título, situação derivada da API e o último motorista', async () => {
    montar()
    expect(screen.getByRole('heading', { name: 'Veículos' })).toBeInTheDocument()
    const bau = within(await linha('Caminhão Baú')).getAllByRole('cell')
    expect(bau[0]).toHaveTextContent('Volvo')
    expect(bau[2]).toHaveTextContent('Em rota')
    expect(bau[3]).toHaveTextContent('50.000 km')
    expect(bau[5]).toHaveTextContent('João Pereira')
    expect(within(await linha('Truck')).getAllByRole('cell')[2]).toHaveTextContent('Disponível')
  })

  it('a próxima manutenção é a mais urgente do veículo, e não a de menor km previsto', async () => {
    capturar(
      'get',
      '/manutencao',
      responderJson(
        paginado([
          fabricarManutencao({ id: 1, veiculoId: 1, tipoManutencaoNome: 'Alinhamento', atrasada: false, kmRestantes: 4000 }),
          fabricarManutencao({ id: 2, veiculoId: 1, tipoManutencaoNome: 'Troca de óleo', atrasada: false, kmRestantes: 120 }),
        ]),
      ),
    )
    montar()
    await waitFor(async () =>
      expect(within(await linha('Caminhão Baú')).getAllByRole('cell')[4]).toHaveTextContent('faltam 120 km'),
    )
  })

  it('as pílulas separam quem está em rota de quem está disponível', async () => {
    const { user } = montar()
    await linha('Truck')
    await user.click(screen.getByRole('button', { name: /^Em rota/ }))
    expect(screen.queryByRole('row', { name: /Truck/ })).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: /^Disponíveis/ }))
    expect(await linha('Truck')).toBeInTheDocument()
    expect(screen.queryByRole('row', { name: /Caminhão Baú/ })).not.toBeInTheDocument()
  })

  it('frota vazia', async () => {
    montar('Admin', [])
    expect(await screen.findByText('Nenhum veículo cadastrado ainda.')).toBeInTheDocument()
  })

  it.each<[Role, boolean, boolean]>([
    ['Admin', true, true],
    ['Supervisor', true, true],
    ['Operador', false, false],
    ['Motorista', false, false],
  ])('%s: editar=%s, excluir=%s', async (papel, editar, excluir) => {
    montar(papel)
    await linha('Truck')
    expect(screen.queryAllByRole('button', { name: /^Editar o veículo/ })).toHaveLength(editar ? 2 : 0)
    expect(screen.queryAllByRole('button', { name: /^Excluir o veículo/ })).toHaveLength(excluir ? 2 : 0)
    expect(!!screen.queryByRole('button', { name: 'Novo veículo' })).toBe(editar)
    const dossie = screen.queryByRole('link', { name: 'Dossiê do veículo XYZ9K88' })
    if (papel === 'Motorista') expect(dossie).not.toBeInTheDocument()
    else expect(dossie).toHaveAttribute('href', '/veiculos/2/dossie')
  })
})

describe('VeiculosPage — cadastro e edição', () => {
  it('cadastra com a placa em maiúsculas e sem histórico de viagem', async () => {
    const criar = capturar('post', '/veiculo', responderJson(TRUCK))
    const { user, lista } = montar()
    await user.click(await screen.findByRole('button', { name: 'Novo veículo' }))
    const dialogo = screen.getByRole('dialog', { name: 'Novo veículo' })

    await preencher(user, dialogo)
    expect(within(dialogo).getByLabelText('Placa')).toHaveValue('QWE1R23')
    await user.click(within(dialogo).getByRole('button', { name: 'Cadastrar' }))

    await waitFor(() => expect(criar).toHaveLength(1))
    expect(criar[0].corpo).toEqual({
      nomeVeiculo: 'Van',
      marcaVeiculo: 'Fiat',
      placa: 'QWE1R23',
      quilometragem: 1200,
      ultimoMotorista: null,
      dataUltimaViagem: null,
      ano: 2022,
      capacidadeTanque: 80,
      categoriaVeiculoId: 2,
    })
    await waitFor(() => expect(lista.length).toBeGreaterThan(1))
  })

  it('a edição reenvia último motorista e última viagem — o PUT substitui o registro inteiro', async () => {
    const atualizar = capturar('put', '/veiculo/:id', responderJson(BAU))
    const { user } = montar()
    await user.click(await screen.findByRole('button', { name: 'Editar o veículo ABC1D01' }))
    const dialogo = screen.getByRole('dialog', { name: 'Editar veículo' })

    await user.clear(within(dialogo).getByLabelText('Quilometragem'))
    await user.type(within(dialogo).getByLabelText('Quilometragem'), '51000')
    await user.click(within(dialogo).getByRole('button', { name: 'Salvar alterações' }))

    await waitFor(() => expect(atualizar).toHaveLength(1))
    expect(atualizar[0].url.pathname).toMatch(/\/veiculo\/1$/)
    expect(atualizar[0].corpo).toEqual({
      nomeVeiculo: 'Caminhão Baú',
      marcaVeiculo: 'Volvo',
      placa: 'ABC1D01',
      quilometragem: 51_000,
      ultimoMotorista: 'João Pereira',
      dataUltimaViagem: '2026-11-10T00:00:00',
      ano: 2019,
      capacidadeTanque: 300,
      categoriaVeiculoId: 1,
      ativo: true,
    })
  })

  it('placa duplicada (422) aparece literal', async () => {
    capturar('post', '/veiculo', responderErro(422, ['Já existe um veículo com a placa QWE1R23.']))
    const { user } = montar()
    await user.click(await screen.findByRole('button', { name: 'Novo veículo' }))
    const dialogo = screen.getByRole('dialog', { name: 'Novo veículo' })
    await preencher(user, dialogo)
    await user.click(within(dialogo).getByRole('button', { name: 'Cadastrar' }))
    expect(await within(dialogo).findByText('Já existe um veículo com a placa QWE1R23.')).toBeInTheDocument()
  })
})

describe('VeiculosPage — exclusão', () => {
  it('exclui depois de confirmar', async () => {
    const excluir = capturar('delete', '/veiculo/:id')
    const { user } = montar()
    await user.click(await screen.findByRole('button', { name: 'Excluir o veículo XYZ9K88' }))
    await user.click(within(screen.getByRole('alertdialog', { name: 'Excluir veículo' })).getByRole('button', { name: 'Excluir' }))
    await waitFor(() => expect(excluir).toHaveLength(1))
    expect(excluir[0].url.pathname).toMatch(/\/veiculo\/2$/)
  })

  it('veículo com rotas (422) não sai, e o motivo aparece no diálogo', async () => {
    const mensagem = 'Não é possível excluir um veículo com rotas associadas.'
    capturar('delete', '/veiculo/:id', responderErro(422, [mensagem]))
    const { user } = montar()
    await user.click(await screen.findByRole('button', { name: 'Excluir o veículo ABC1D01' }))
    const confirmacao = screen.getByRole('alertdialog')
    await user.click(within(confirmacao).getByRole('button', { name: 'Excluir' }))
    expect(await within(confirmacao).findByText(mensagem)).toBeInTheDocument()
  })
})

describe('VeiculosPage — inativar', () => {
  const VENDIDO = fabricarVeiculo({ categoriaVeiculoId: 3, categoriaNome: 'Reboque', id: 3, nomeVeiculo: 'Vendido', placa: 'OLD1A11', ativo: false })

  it('o inativo sai da lista e das contagens, e só aparece na pílula dele', async () => {
    const { user } = montar('Admin', [BAU, TRUCK, VENDIDO])
    await linha('Truck')
    expect(screen.queryByRole('row', { name: /Vendido/ })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: /^Ativos/ })).toHaveTextContent('2')
    expect(screen.getByRole('button', { name: /^Disponíveis/ })).toHaveTextContent('1')

    await user.click(screen.getByRole('button', { name: /^Inativos/ }))
    expect(within(await linha('Vendido')).getAllByRole('cell')[2]).toHaveTextContent('Inativo')
    expect(screen.queryByRole('row', { name: /Truck/ })).not.toBeInTheDocument()
  })

  it.each([
    ['Truck', 'Inativar', false],
    ['Vendido', 'Ativar', true],
  ])('%s: "%s" troca só a situação e recarrega frota e manutenções', async (nome, botao, ativo) => {
    const atualizar = capturar('put', '/veiculo/:id', responderJson(TRUCK))
    const { user, lista } = montar('Supervisor', [TRUCK, VENDIDO])
    const manutencoes = capturar('get', '/manutencao', responderJson(paginado([])))
    await linha('Truck')
    if (ativo) await user.click(screen.getByRole('button', { name: /^Inativos/ }))
    const antes = { lista: lista.length, manutencoes: manutencoes.length }
    await user.click(within(await linha(nome)).getByRole('button', { name: botao }))

    await waitFor(() => expect(atualizar).toHaveLength(1))
    const v = ativo ? VENDIDO : TRUCK
    expect(atualizar[0].corpo).toEqual({
      nomeVeiculo: v.nomeVeiculo,
      marcaVeiculo: v.marcaVeiculo,
      placa: v.placa,
      quilometragem: v.quilometragem,
      ultimoMotorista: null,
      dataUltimaViagem: null,
      ano: v.ano,
      capacidadeTanque: v.capacidadeTanque,
      categoriaVeiculoId: v.categoriaVeiculoId,
      ativo,
    })
    await waitFor(() => {
      expect(lista.length).toBeGreaterThan(antes.lista)
      expect(manutencoes.length).toBeGreaterThan(antes.manutencoes)
    })
  })

  it('inativar um veículo em rota (422) mostra o motivo na tela', async () => {
    const mensagem = 'Este veículo está em rota. Encerre a rota antes de inativá-lo.'
    capturar('put', '/veiculo/:id', responderErro(422, [mensagem]))
    const { user } = montar()
    await user.click(within(await linha('Caminhão Baú')).getByRole('button', { name: 'Inativar' }))
    expect(await screen.findByText(mensagem)).toBeInTheDocument()
  })

  it('o operador não inativa', async () => {
    montar('Operador')
    await linha('Truck')
    expect(screen.queryByRole('button', { name: 'Inativar' })).not.toBeInTheDocument()
  })
})

describe('VeiculosPage — categoria', () => {
  it('o aviso conta os ativos sem categoria e leva até eles', async () => {
    const { user } = montar('Supervisor')
    expect(await linha('Caminhão Baú')).toHaveTextContent('Caminhão pesado')
    expect(screen.getByText('1 veículo ativo sem categoria.')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Ver quais' }))
    expect(screen.getByLabelText('Filtrar por categoria')).toHaveValue('sem')
    expect(screen.queryByRole('row', { name: /Caminhão Baú/ })).not.toBeInTheDocument()
    expect(await linha('Truck')).toBeInTheDocument()
    expect(screen.queryByText(/sem categoria\.$/)).not.toBeInTheDocument()
  })

  it('o filtro vale para a lista e para as contagens', async () => {
    const { user } = montar('Motorista')
    await linha('Truck')
    expect(screen.queryByRole('button', { name: 'Ver quais' })).not.toBeInTheDocument()
    await user.selectOptions(screen.getByLabelText('Filtrar por categoria'), 'Caminhão pesado')
    expect(screen.queryByRole('row', { name: /Truck/ })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: /^Ativos/ })).toHaveTextContent('1')
    await user.click(screen.getByRole('button', { name: /^Disponíveis/ }))
    expect(screen.getByText('Nenhum veículo com estes filtros.')).toBeInTheDocument()
  })

  it('sem nenhuma categoria em uso, não há filtro nem aviso', async () => {
    montar('Admin', [TRUCK])
    await linha('Truck')
    expect(screen.queryByLabelText('Filtrar por categoria')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Ver quais' })).not.toBeInTheDocument()
  })

  it('o formulário só oferece a categoria inativa a quem já a tem', async () => {
    const { user } = montar('Admin', [{ ...BAU, categoriaVeiculoId: 3, categoriaNome: 'Reboque' }, TRUCK])
    await user.click(await screen.findByRole('button', { name: 'Editar o veículo ABC1D01' }))
    const edicao = screen.getByRole('dialog', { name: 'Editar veículo' })
    await within(edicao).findByRole('option', { name: 'Reboque' })
    expect(within(edicao).getByLabelText('Categoria')).toHaveValue('3')
    await user.click(within(edicao).getByRole('button', { name: 'Cancelar' }))

    await user.click(screen.getByRole('button', { name: 'Novo veículo' }))
    const novo = screen.getByRole('dialog', { name: 'Novo veículo' })
    await within(novo).findByRole('option', { name: 'Van e furgão' })
    expect(within(novo).queryByRole('option', { name: 'Reboque' })).not.toBeInTheDocument()
  })
})
