import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { capturar, responderJson } from '../test/capturar'
import { fabricarTipoCombustivel } from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { testarCatalogo } from '../test/suiteCatalogo'
import { TiposCombustivelPage } from './TiposCombustivelPage'

testarCatalogo({
  tela: () => <TiposCombustivelPage />,
  titulo: 'Tipos de combustível',
  recurso: '/tipocombustivel',
  botaoNovo: 'Novo tipo',
  dialogoNovo: 'Novo tipo de combustível',
  dialogoEdicao: 'Editar tipo de combustível',
  tituloExclusao: 'Excluir tipo de combustível',
  textoVazio: /cadastre o primeiro para poder lançar abastecimentos/,
  itens: [
    fabricarTipoCombustivel({ id: 1, nome: 'Diesel S10', ativo: true }),
    fabricarTipoCombustivel({ id: 2, nome: 'Gasolina comum', ativo: false }),
  ],
  descricao: (t) => `o tipo ${t.nome}`,
  rotuloNome: 'Nome',
  rotuloSituacao: 'Situação',
  situacao: { ativo: 'Ativo', inativo: 'Inativo' },
  alternar: { desativar: 'Inativar', ativar: 'Ativar' },
  preencherNovo: async (user, dialogo) => {
    await user.type(within(dialogo).getByLabelText('Nome'), ' GNV ')
  },
  corpoNovo: { nome: 'GNV' },
  corpoRenomeado: () => ({ nome: 'Renomeado', ativo: true }),
  corpoInativado: (t) => ({ nome: t.nome, ativo: false }),
})

describe('Tipos de combustível — orientação ao usuário', () => {
  it('diz onde o catálogo é usado e, no cadastro, o que acontece ao inativar', async () => {
    capturar('get', '/tipocombustivel', responderJson([]))
    renderizar(<TiposCombustivelPage />, { papel: 'Admin' })
    expect(await screen.findByText(/alimenta o seletor da tela de abastecimentos/)).toBeInTheDocument()

    await userEvent.setup().click(screen.getByRole('button', { name: 'Novo tipo' }))
    expect(within(screen.getByRole('dialog', { name: 'Novo tipo de combustível' })).getByText(/continua nomeando os abastecimentos antigos/)).toBeInTheDocument()
  })
})
