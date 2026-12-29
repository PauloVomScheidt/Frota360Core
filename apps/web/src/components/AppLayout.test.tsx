import { screen, within } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { tokenStorage } from '../api/tokenStorage'
import type { Role } from '../api/types'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { fabricarSessao } from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { RotaAtual } from '../test/RotaAtual'
import { AppLayout, PageHeader } from './AppLayout'

/**
 * As telas internas e quem as alcança — a tabela do §2 de docs/contexto-web.md, escrita a
 * partir da documentação. `/perfil` fica de fora: não é item de menu, é o bloco do avatar.
 */
const TELAS: Record<string, Role[]> = {
  '/dashboard': ['Admin', 'Supervisor', 'Operador'],
  '/motoristas': ['Admin', 'Supervisor', 'Operador'],
  '/veiculos': ['Admin', 'Supervisor', 'Operador', 'Motorista'],
  '/rotas': ['Admin', 'Supervisor', 'Operador'],
  '/manutencoes': ['Admin', 'Supervisor', 'Operador', 'Motorista'],
  '/abastecimentos': ['Admin', 'Supervisor', 'Operador', 'Motorista'],
  '/documentos': ['Admin', 'Supervisor', 'Operador'],
  '/despesas': ['Admin', 'Supervisor', 'Operador'],
  '/custos': ['Admin', 'Supervisor', 'Operador'],
  '/indicadores': ['Admin', 'Supervisor', 'Operador'],
  '/minhas-rotas': ['Motorista'],
  '/categorias-veiculo': ['Admin', 'Supervisor'],
  '/tipos-manutencao': ['Admin', 'Supervisor'],
  '/tipos-despesa': ['Admin', 'Supervisor'],
  '/tipos-combustivel': ['Admin', 'Supervisor'],
  '/postos': ['Admin', 'Supervisor'],
  '/importar': ['Admin', 'Supervisor'],
  '/usuarios': ['Admin'],
  '/convites': ['Admin'],
  '/auditoria': ['Admin'],
}

const telasDo = (papel: Role) =>
  Object.entries(TELAS)
    .filter(([, papeis]) => papeis.includes(papel))
    .map(([rota]) => rota)
    .sort()

function layout(papel: Role = 'Admin', nomeEmpresa: string | null = 'Transportes Horizonte Ltda') {
  tokenStorage.setSession(fabricarSessao({ nome: 'Ana Souza', role: papel, nomeEmpresa: nomeEmpresa ?? undefined }))
  return renderizar(
    <Routes>
      <Route
        path="/painel"
        element={
          <AppLayout>
            <PageHeader titulo="Conteúdo da tela" subtitulo="Subtítulo" acoes={<button type="button">Ação</button>} />
          </AppLayout>
        }
      />
      <Route path="*" element={<RotaAtual />} />
    </Routes>,
    { rota: '/painel' },
  )
}

const menu = () => within(screen.getByRole('navigation'))
const rotasDoMenu = () =>
  menu()
    .getAllByRole('link')
    .map((link) => link.getAttribute('href'))
    .sort()

describe('AppLayout — menu por papel', () => {
  it.each<Role>(['Admin', 'Supervisor', 'Operador', 'Motorista'])(
    '%s vê no menu exatamente as telas que pode abrir',
    (papel) => {
      layout(papel)
      expect(rotasDoMenu()).toEqual(telasDo(papel))
    },
  )

  it.each<[Role, string[]]>([
    ['Admin', ['Operação', 'Financeiro', 'Parametrização', 'Controle']],
    ['Supervisor', ['Operação', 'Financeiro', 'Parametrização']],
    ['Operador', ['Operação', 'Financeiro']],
    ['Motorista', ['Operação', 'Visualização']],
  ])('%s vê as categorias %o', (papel, categorias) => {
    layout(papel)
    expect(menu().getAllByRole('button').map((b) => b.textContent)).toEqual(categorias)
  })

  it('recolher uma categoria esconde os itens dela', async () => {
    const { user } = layout('Admin')
    const controle = menu().getByRole('button', { name: 'Controle' })
    expect(controle).toHaveAttribute('aria-expanded', 'true')

    await user.click(controle)

    expect(controle).toHaveAttribute('aria-expanded', 'false')
    expect(menu().queryByRole('link', { name: 'Auditoria' })).not.toBeInTheDocument()
    expect(menu().getByRole('link', { name: 'Postos' })).toBeInTheDocument()
  })

  it('recolher a sidebar some com os rótulos, mantém os itens e lembra a preferência', async () => {
    const { user } = layout('Operador')
    await user.click(screen.getByRole('button', { name: 'Expandir ou recolher menu' }))

    expect(localStorage.getItem('frota360.sidebarExpanded')).toBe('false')
    expect(menu().queryByText('Custos')).not.toBeInTheDocument()
    expect(menu().getByTitle('Custos')).toHaveAttribute('href', '/custos')
    expect(rotasDoMenu()).toEqual(telasDo('Operador'))
  })

  it('a sidebar abre recolhida para quem a deixou assim', () => {
    localStorage.setItem('frota360.sidebarExpanded', 'false')
    layout('Operador')
    expect(menu().queryByRole('button', { name: 'Operação' })).not.toBeInTheDocument()
  })
})

describe('AppLayout — pendências, lançar e tema', () => {
  it('o contador de Manutenções soma atrasadas e vencendo', async () => {
    capturar('get', '/manutencao/resumo', responderJson({ atrasadas: 2, vencendo: 3, urgentes: [] }))
    layout('Operador')
    expect(await menu().findByTitle('5 atrasadas ou vencendo')).toHaveTextContent('5')
  })

  it('o contador de Documentos soma vencidos e vencendo, e some sem pendência', async () => {
    capturar('get', '/manutencao/resumo', responderJson({ atrasadas: 0, vencendo: 0, urgentes: [] }))
    capturar('get', '/documento/resumo', responderJson({ vencidos: 1, vencendo: 3, urgentes: [] }))
    layout('Operador')
    expect(await menu().findByTitle('4 vencidos ou vencendo')).toHaveTextContent('4')
    expect(menu().queryByTitle(/atrasadas/)).not.toBeInTheDocument()
  })

  it('o motorista não pede os resumos, que lhe respondem 403, nem vê "Lançar"', () => {
    const resumo = capturar('get', '/manutencao/resumo', responderErro(403, ['Sem permissão.']))
    const documentos = capturar('get', '/documento/resumo', responderErro(403, ['Sem permissão.']))
    layout('Motorista')
    expect(screen.queryByRole('button', { name: 'Lançar' })).not.toBeInTheDocument()
    expect(resumo).toHaveLength(0)
    expect(documentos).toHaveLength(0)
  })

  it.each<[Role, string[]]>([
    ['Admin', ['Rota', 'Abastecimento', 'Despesa', 'Manutenção']],
    ['Supervisor', ['Rota', 'Abastecimento', 'Despesa', 'Manutenção']],
    ['Operador', ['Rota', 'Abastecimento', 'Despesa']],
  ])('%s lança só o que pode cadastrar', async (papel, esperados) => {
    const { user } = layout(papel)
    const antes = screen.getAllByRole('link')
    await user.click(screen.getByRole('button', { name: 'Lançar' }))
    const novos = screen.getAllByRole('link').filter((l) => !antes.includes(l))
    expect(novos.map((l) => l.textContent)).toEqual(esperados)
  })

  it('Escape fecha o menu "Lançar" e devolve o foco ao botão', async () => {
    const { user } = layout('Admin')
    const lancar = screen.getByRole('button', { name: 'Lançar' })
    await user.click(lancar)
    await user.keyboard('{Escape}')
    expect(lancar).toHaveAttribute('aria-expanded', 'false')
    expect(lancar).toHaveFocus()
  })

  it('o modo escuro marca o documento e fica lembrado', async () => {
    const { user } = layout('Admin')
    await user.click(screen.getByRole('button', { name: 'Modo escuro' }))
    expect(document.documentElement).toHaveAttribute('data-tema', 'escuro')
    expect(localStorage.getItem('frota360.tema')).toBe('escuro')
    expect(screen.getByRole('button', { name: 'Modo escuro' })).toHaveAttribute('aria-pressed', 'true')

    await user.click(screen.getByRole('button', { name: 'Modo claro' }))
    expect(document.documentElement).not.toHaveAttribute('data-tema')
  })

  it('categoria recolhida continua recolhida na tela seguinte', async () => {
    const { user, unmount } = layout('Admin')
    await user.click(menu().getByRole('button', { name: 'Controle' }))
    unmount()
    layout('Admin')
    expect(menu().getByRole('button', { name: 'Controle' })).toHaveAttribute('aria-expanded', 'false')
  })
})

describe('AppLayout — gaveta em tela estreita', () => {
  beforeEach(() =>
    vi.stubGlobal('matchMedia', () => ({ matches: true, addEventListener: () => {}, removeEventListener: () => {} })),
  )
  afterEach(() => vi.unstubAllGlobals())

  it('abre com o foco em fechar, e Escape devolve o foco a quem abriu', async () => {
    const { user } = layout('Admin')
    const abrir = screen.getByRole('button', { name: 'Abrir menu' })
    await user.click(abrir)
    expect(screen.getByRole('button', { name: 'Fechar menu' })).toHaveFocus()
    await user.keyboard('{Escape}')
    expect(abrir).toHaveFocus()
  })
})

describe('AppLayout — cabeçalho', () => {
  it('mostra o nome da empresa, com o nome inteiro no title', () => {
    layout('Supervisor', 'Transportes Horizonte Ltda')
    const empresa = screen.getByText('Transportes Horizonte Ltda')
    expect(empresa).toBeInTheDocument()
    expect(empresa.parentElement).toHaveAttribute('title', 'Transportes Horizonte Ltda')
  })

  it('sessão antiga sem nome da empresa não quebra: o bloco só não aparece', () => {
    layout('Supervisor', null)
    expect(screen.queryByText('Transportes Horizonte Ltda')).not.toBeInTheDocument()
    expect(screen.getByText('Ana Souza')).toBeInTheDocument()
  })

  it('o bloco do usuário leva ao perfil, com iniciais, nome e papel', () => {
    layout('Motorista')
    const perfil = screen.getByRole('link', { name: /Ana Souza/ })
    expect(perfil).toHaveAttribute('href', '/perfil')
    expect(perfil).toHaveTextContent('AS')
    expect(perfil).toHaveTextContent('Motorista')
  })

  it('o PageHeader mostra título, subtítulo e a ação da tela', () => {
    layout()
    expect(screen.getByRole('heading', { name: 'Conteúdo da tela' })).toBeInTheDocument()
    expect(screen.getByText('Subtítulo')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Ação' })).toBeInTheDocument()
  })
})

describe('AppLayout — sair', () => {
  it('chama POST /auth/logout, limpa a sessão e o cache e vai para o login', async () => {
    const sair = capturar('post', '/auth/logout', responderJson(null))
    const { user, queryClient } = layout('Admin')
    queryClient.setQueryData(['veiculos'], ['dado da empresa'])

    await user.click(screen.getByRole('button', { name: 'Sair' }))

    expect(await screen.findByRole('status', { name: 'Rota atual' })).toHaveTextContent('/login')
    expect(sair).toHaveLength(1)
    expect(tokenStorage.getUser()).toBeNull()
    expect(queryClient.getQueryData(['veiculos'])).toBeUndefined()
  })

  it.each([
    ['500', responderErro(500, ['Erro interno.'])],
    ['rede fora', () => Response.error()],
  ])('sair funciona mesmo com a API respondendo %s', async (_, resposta) => {
    capturar('post', '/auth/logout', resposta)
    const { user, queryClient } = layout('Admin')
    queryClient.setQueryData(['veiculos'], ['dado da empresa'])

    await user.click(screen.getByRole('button', { name: 'Sair' }))

    expect(await screen.findByRole('status', { name: 'Rota atual' })).toHaveTextContent('/login')
    expect(tokenStorage.getUser()).toBeNull()
    expect(queryClient.getQueryData(['veiculos'])).toBeUndefined()
  })
})
