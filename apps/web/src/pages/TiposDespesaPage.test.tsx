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
    fabricarTipoDespesa({ id: 1, nome: 'Pedágio', ativo: true }),
    fabricarTipoDespesa({ id: 2, nome: 'Lavagem', ativo: false }),
  ],
  descricao: (t) => `o tipo ${t.nome}`,
  rotuloNome: 'Nome',
  rotuloSituacao: 'Situação',
  situacao: { ativo: 'Ativo', inativo: 'Inativo' },
  alternar: { desativar: 'Inativar', ativar: 'Ativar' },
  preencherNovo: async (user, dialogo) => {
    await user.type(within(dialogo).getByLabelText('Nome'), 'Multa de trânsito')
  },
  corpoNovo: { nome: 'Multa de trânsito' },
  corpoRenomeado: () => ({ nome: 'Renomeado', ativo: true }),
  corpoInativado: (t) => ({ nome: t.nome, ativo: false }),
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
