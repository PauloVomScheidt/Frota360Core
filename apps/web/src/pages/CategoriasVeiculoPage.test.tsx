import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { capturar, responderJson } from '../test/capturar'
import { fabricarCategoriaVeiculo } from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { testarCatalogo } from '../test/suiteCatalogo'
import { CategoriasVeiculoPage } from './CategoriasVeiculoPage'

testarCatalogo({
  tela: () => <CategoriasVeiculoPage />,
  titulo: 'Categorias de veículo',
  recurso: '/categoriaveiculo',
  botaoNovo: 'Nova categoria',
  dialogoNovo: 'Nova categoria de veículo',
  dialogoEdicao: 'Editar categoria de veículo',
  tituloExclusao: 'Excluir categoria de veículo',
  textoVazio: /Nenhuma categoria cadastrada ainda/,
  itens: [
    fabricarCategoriaVeiculo({ id: 1, nome: 'Van e furgão', ativo: true }),
    fabricarCategoriaVeiculo({ id: 2, nome: 'Moto', ativo: false }),
  ],
  descricao: (t) => `a categoria ${t.nome}`,
  rotuloNome: 'Nome',
  rotuloSituacao: 'Situação',
  situacao: { ativo: 'Ativa', inativo: 'Inativa' },
  alternar: { desativar: 'Inativar', ativar: 'Ativar' },
  preencherNovo: async (user, dialogo) => {
    await user.type(within(dialogo).getByLabelText('Nome'), ' Reboque ')
  },
  corpoNovo: { nome: 'Reboque' },
  corpoRenomeado: () => ({ nome: 'Renomeado', ativo: true }),
  corpoInativado: (t) => ({ nome: t.nome, ativo: false }),
})

describe('Categorias de veículo — orientação ao usuário', () => {
  it('diz para que serve a categoria', async () => {
    capturar('get', '/categoriaveiculo', responderJson([]))
    renderizar(<CategoriasVeiculoPage />, { papel: 'Supervisor' })
    expect(await screen.findByText(/para comparar custo e consumo entre eles/)).toBeInTheDocument()
  })
})
