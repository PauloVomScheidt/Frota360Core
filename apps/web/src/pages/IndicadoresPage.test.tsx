import { screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { Role } from '../api/types'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { COMBUSTIVEL, CUSTO, KM, MANUTENCAO, USO } from '../test/indicadores'
import { renderizar } from '../test/renderizar'
import { IndicadoresPage } from './IndicadoresPage'

function montar({ papel = 'Admin', rota = '/indicadores', km = KM, custo = CUSTO }: { papel?: Role; rota?: string; km?: typeof KM; custo?: typeof CUSTO } = {}) {
  const consultas = {
    manutencao: capturar('get', '/indicador/manutencao', responderJson(MANUTENCAO)),
    km: capturar('get', '/indicador/km-sem-rota', responderJson(km)),
    combustivel: capturar('get', '/indicador/combustivel', responderJson(COMBUSTIVEL)),
    uso: capturar('get', '/indicador/uso', responderJson(USO)),
    custo: capturar('get', '/indicador/custo-por-km', responderJson(custo)),
  }
  return { ...renderizar(<IndicadoresPage />, { rota, papel }), consultas }
}

const cartao = (nome: string) => screen.findByRole('group', { name: nome })

async function abrirMetas(user: ReturnType<typeof renderizar>['user']) {
  await user.click(await screen.findByRole('button', { name: 'Alterar metas' }))
}

describe('IndicadoresPage', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 11, 29, 10, 0))
  })
  afterEach(() => vi.useRealTimers())

  it.each([
    ['Manutenção no prazo', '33,3%', '1 de 3 no prazo', 'Meta mínima90%', 'Novembro de 202685,7%'],
    ['Km sem rota', '3,8%', '150 km sem explicação, em 2 intervalos', 'Meta máxima5%', 'Novembro de 20260%'],
    ['Preço do combustível', '5%', 'R$ 60,00 acima do posto mais barato', 'Meta máxima3%', 'Novembro de 2026—'],
    ['Uso da frota', '75%', '30 dias com rota de 40 dias úteis', 'Meta mínima70%', 'Novembro de 202660%'],
    ['Custo por km', '1', 'de 2 veículos passaram do limite da categoria', 'Limite acima da média20%', 'Novembro de 20260'],
  ])('%s mostra o valor, a conta, a meta e o mês anterior', async (nome, valor, conta, meta, anterior) => {
    montar()
    await waitFor(async () => expect(await cartao(nome)).toHaveTextContent(conta))
    for (const texto of [valor, meta, anterior]) expect(await cartao(nome)).toHaveTextContent(texto)
  })

  it('sem dado mostra travessão e o motivo, nunca zero', async () => {
    montar({
      km: { ...KM, percentual: null, percentualMesAnterior: null, intervalos: 0 },
      custo: { ...CUSTO, acima: null, acimaMesAnterior: null, comparados: 0 },
    })
    await screen.findByText('nenhum km rodado neste mês')
    expect(await cartao('Km sem rota')).toHaveTextContent('Km sem rota—')
    await waitFor(async () => expect(await cartao('Custo por km')).toHaveTextContent('Custo por km—nenhuma categoria com dois veículos'))
  })

  it('o mês vale para os cinco e segue para o detalhe', async () => {
    const { user, consultas } = montar()
    await user.selectOptions(await screen.findByLabelText('Mês'), 'Janeiro de 2026')
    for (const consulta of Object.values(consultas)) {
      await waitFor(() => expect(consulta).toHaveLength(2))
      expect(Object.fromEntries(consulta[1].url.searchParams)).toEqual({ ano: '2026', mes: '1' })
    }
    expect(await screen.findByRole('link', { name: 'Ver detalhes: Uso da frota' })).toHaveAttribute('href', '/indicadores/uso?mes=2026-01')
    expect(screen.getByRole('link', { name: 'Ver em Rotas: Km sem rota' })).toHaveAttribute('href', '/rotas?aba=semRota')
    expect(await cartao('Uso da frota')).toHaveTextContent('Dezembro de 2025')
  })

  it('mês inválido na URL cai no corrente', async () => {
    const { consultas } = montar({ rota: '/indicadores?mes=1999-99' })
    await waitFor(() => expect(consultas.uso).toHaveLength(1))
    expect(consultas.uso[0].url.searchParams.get('mes')).toBe('12')
  })

  it('a falha de um não derruba os outros', async () => {
    montar()
    capturar('get', '/indicador/uso', responderErro(500, ['Erro']))
    await waitFor(async () => expect(await cartao('Uso da frota')).toHaveTextContent('Não foi possível carregar.'))
    await waitFor(async () => expect(await cartao('Km sem rota')).toHaveTextContent('3,8%'))
  })

  it('o Admin altera as metas e os indicadores são recarregados', async () => {
    const alterar = capturar('put', '/indicador/metas', responderJson(null))
    const { user, consultas } = montar()
    await abrirMetas(user)
    const dialogo = within(screen.getByRole('dialog'))
    expect(dialogo.getByLabelText('Manutenção no prazo, mínimo (%)')).toHaveValue(90)
    const campo = dialogo.getByLabelText('Uso da frota, mínimo (%)')
    await user.clear(campo)
    await user.type(campo, '60')
    await user.click(dialogo.getByRole('button', { name: 'Salvar' }))

    await waitFor(() => expect(alterar).toHaveLength(1))
    expect(alterar[0].corpo).toEqual({ manutencaoNoPrazo: 90, kmSemRota: 5, precoDoCombustivel: 3, usoDaFrota: 60, custoPorKm: 20 })
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(consultas.uso).toHaveLength(2)
  })

  it('a recusa da meta aparece no diálogo', async () => {
    capturar('put', '/indicador/metas', responderErro(400, ['A meta de uso da frota deve estar entre 1 e 100%.']))
    const { user } = montar()
    await abrirMetas(user)
    await user.click(screen.getByRole('button', { name: 'Salvar' }))
    expect(await screen.findByText('A meta de uso da frota deve estar entre 1 e 100%.')).toBeInTheDocument()
  })

  it.each<Role>(['Supervisor', 'Operador'])('%s vê os indicadores, mas não altera as metas', async (papel) => {
    montar({ papel })
    await screen.findByText('1 de 3 no prazo')
    await screen.findByText('30 dias com rota de 40 dias úteis')
    expect(screen.queryByRole('button', { name: 'Alterar metas' })).not.toBeInTheDocument()
  })
})
