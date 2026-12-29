import { within } from '@testing-library/react'
import { fabricarCategoriaVeiculo } from '../test/fabricas'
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
