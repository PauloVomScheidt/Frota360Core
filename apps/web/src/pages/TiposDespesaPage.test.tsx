import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { capturar, responderJson } from '../test/capturar'
import { fabricarTipoDespesa } from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { testarCatalogo } from '../test/suiteCatalogo'
import { TiposDespesaPage } from './TiposDespesaPage'

testarCatalogo({
  tela: () => <TiposDespesaPage />,
  titulo: 'Tipos de despesa',
  recurso: '/tipodespesa',
  botaoNovo: 'Novo tipo',
  dialogoNovo: 'Novo tipo de despesa',
  dialogoEdicao: 'Editar tipo de despesa',
  tituloExclusao: 'Excluir tipo de despesa',
  textoVazio: /cadastre o primeiro para poder lançar despesas/,
  itens: [
    fabricarTipoDespesa({ id: 1, nome: 'Pedágio', ativo: true, exigeMotorista: true }),
    fabricarTipoDespesa({ id: 2, nome: 'Lavagem', ativo: false }),
  ],
  descricao: (t) => `o tipo ${t.nome}`,
  rotuloNome: 'Nome',
  rotuloSituacao: 'Situação',
  situacao: { ativo: 'Ativo', inativo: 'Inativo' },
  alternar: { desativar: 'Inativar', ativar: 'Ativar' },
  preencherNovo: async (user, dialogo) => {
    await user.type(within(dialogo).getByLabelText('Nome'), 'Multa de trânsito')
    await user.selectOptions(within(dialogo).getByLabelText('Motorista'), 'Obrigatório')
  },
  corpoNovo: { nome: 'Multa de trânsito', exigeMotorista: true },
  corpoRenomeado: () => ({ nome: 'Renomeado', ativo: true, exigeMotorista: true }),
  corpoInativado: (t) => ({ nome: t.nome, ativo: false, exigeMotorista: true }),
})

describe('Tipos de despesa — motorista obrigatório', () => {
  it('a tabela diz quais tipos exigem motorista, e o cadastro abre em opcional', async () => {
    capturar(
      'get',
      '/tipodespesa',
      responderJson([
        fabricarTipoDespesa({ id: 1, nome: 'Multa', exigeMotorista: true }),
        fabricarTipoDespesa({ id: 2, nome: 'IPVA' }),
      ]),
    )
    const { user } = renderizar(<TiposDespesaPage />, { papel: 'Admin' })
    expect(await screen.findByRole('row', { name: /Multa/ })).toHaveTextContent('Obrigatório')
    expect(screen.getByRole('row', { name: /IPVA/ })).toHaveTextContent('Opcional')

    await user.click(screen.getByRole('button', { name: 'Novo tipo' }))
    expect(within(screen.getByRole('dialog')).getByLabelText('Motorista')).toHaveDisplayValue('Opcional')
  })
})

describe('Tipos de despesa — orientação ao usuário', () => {
  it('diz onde o catálogo é usado e, no cadastro, o que acontece ao inativar', async () => {
    capturar('get', '/tipodespesa', responderJson([]))
    renderizar(<TiposDespesaPage />, { papel: 'Admin' })
    expect(await screen.findByText(/alimenta o seletor da tela de despesas/)).toBeInTheDocument()

    await userEvent.setup().click(screen.getByRole('button', { name: 'Novo tipo' }))
    expect(within(screen.getByRole('dialog', { name: 'Novo tipo de despesa' })).getByText(/aparece como categoria na tela de custos/)).toBeInTheDocument()
  })
})
