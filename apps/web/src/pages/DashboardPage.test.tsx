import { screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ResumoCustosResponse, ResumoManutencoes, Role, RotaResponse } from '../api/types'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { porTextoCompleto } from '../test/consultas'
import {
  fabricarCustoPorMes,
  fabricarCustoPorVeiculo,
  fabricarDocumento,
  fabricarManutencao,
  fabricarResumoCustos,
  fabricarRota,
  fabricarVeiculo,
  paginado,
} from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { DashboardPage } from './DashboardPage'

// Hoje é 12/11/2026: o mês vai de 01 a 12/11, a comparação de 01 a 12/10 e o semestre de 01/06 a 12/11.
const MES = { de: '2026-11-01', ate: '2026-11-12' }
const COMPARACAO = { de: '2026-10-01', ate: '2026-10-12' }
const SEMESTRE = { de: '2026-06-01', ate: '2026-11-12' }

const CUSTO_DO_MES = fabricarResumoCustos({
  totalAbastecimento: 9000,
  totalManutencao: 2400,
  totalDespesa: 600,
  kmTotal: 2000,
  custoPorKm: 0.4567,
  kmOdometroTotal: 3100,
  consumoMedio: 8.46,
  manutencoesSemCustoInformado: 2,
  porVeiculo: [
    fabricarCustoPorVeiculo({ veiculoId: 1, veiculoPlaca: 'ABC1D01', total: 8000, custoPorKm: 0.5 }),
    fabricarCustoPorVeiculo({ veiculoId: 2, veiculoPlaca: 'ABC1D02', total: 4000 }),
    // Rodou no mês e ninguém lançou abastecimento: é pendência, e fica fora do ranking.
    fabricarCustoPorVeiculo({ veiculoId: 3, veiculoPlaca: 'ABC1D03', veiculoNome: 'Caminhão 3', totalAbastecimento: 0, totalManutencao: 0, totalDespesa: 0, total: 0, km: 450 }),
  ],
})
const SEMESTRE_RESUMO = fabricarResumoCustos({
  porMes: [fabricarCustoPorMes(2026, 9), fabricarCustoPorMes(2026, 11, { totalAbastecimento: 9000, totalManutencao: 2400, totalDespesa: 600 })],
})

const MANUTENCOES: ResumoManutencoes = {
  atrasadas: 2,
  vencendo: 1,
  urgentes: [
    fabricarManutencao({ id: 1, tipoManutencaoNome: 'Troca de óleo', veiculoPlaca: 'ABC1D01', atrasada: true, kmRestantes: -320 }),
    fabricarManutencao({ id: 2, tipoManutencaoNome: 'Revisão de freios', veiculoPlaca: 'ABC1D02', atrasada: true, kmRestantes: 800, dataPrevista: '2026-11-05T00:00:00' }),
    fabricarManutencao({ id: 3, tipoManutencaoNome: 'Alinhamento', veiculoPlaca: 'ABC1D02', atrasada: false, kmRestantes: 400 }),
  ],
}

const EM_DIA = fabricarManutencao({ id: 4, veiculoId: 2, tipoManutencaoNome: 'Troca de filtros', veiculoPlaca: 'ABC1D02', atrasada: false, kmRestantes: 6000 })

const ROTAS = [
  fabricarRota({ id: 70, nomeMotorista: 'João Pereira', veiculoPlaca: 'ABC1D01', enderecoPartida: 'Joinville', enderecoChegada: 'Curitiba', dataInicio: '2026-11-09T00:00:00' }),
  fabricarRota({ id: 71, nomeMotorista: 'Carla Souza', veiculoPlaca: 'ABC1D02', enderecoPartida: 'Blumenau', enderecoChegada: 'Itajaí', dataInicio: '2026-11-12T00:00:00', dataCalculoRota: '2026-11-12T00:00:00', distanciaMetros: 47_000, duracaoEstimadaSegundos: 2_880 }),
]

interface Cenario {
  custoDoMes?: ResumoCustosResponse
  custoComparacao?: ResumoCustosResponse
  manutencoes?: ResumoManutencoes
  rotas?: RotaResponse[]
  totalRotas?: number
  manutencoesFalham?: boolean
  totalPendentes?: number
  papel?: Role
}

function montar({
  custoDoMes = CUSTO_DO_MES,
  custoComparacao = fabricarResumoCustos({ totalAbastecimento: 7500, totalManutencao: 2000, totalDespesa: 500 }),
  manutencoes = MANUTENCOES,
  rotas = ROTAS,
  totalRotas = rotas.length,
  manutencoesFalham = false,
  totalPendentes = manutencoes.urgentes.length + 1,
  papel = 'Admin',
}: Cenario = {}) {
  capturar('get', '/veiculo', responderJson([fabricarVeiculo({ id: 1, emRota: true }), fabricarVeiculo({ id: 2, emRota: false })]))
  const rotasAtivas = capturar('get', '/rota', responderJson(paginado(rotas, 1, 100, totalRotas)))
  const kmDoMes = capturar('get', '/rota/resumo', responderJson({ quantidade: 4, kmTotal: 2000 }))
  const custos = capturar('get', '/custo/resumo', ({ params }) => {
    if (params.de === MES.de) return responderJson(custoDoMes)()
    if (params.de === COMPARACAO.de) return responderJson(custoComparacao)()
    return responderJson(SEMESTRE_RESUMO)()
  })
  const pendentes = capturar(
    'get',
    '/manutencao',
    manutencoesFalham ? responderErro(500, ['Erro interno.']) : responderJson(paginado([EM_DIA, ...manutencoes.urgentes], 1, 100, totalPendentes)),
  )
  const resumoManutencoes = capturar(
    'get',
    '/manutencao/resumo',
    manutencoesFalham ? responderErro(500, ['Erro interno.']) : responderJson(manutencoes),
  )
  const tela = renderizar(<DashboardPage />, { rota: '/dashboard', papel })
  return { ...tela, rotasAtivas, kmDoMes, custos, resumoManutencoes, pendentes }
}

async function esperarColuna(rotulo: string, ...textos: string[]) {
  const coluna = screen.getByRole('group', { name: rotulo })
  await waitFor(() => textos.forEach((t) => expect(coluna).toHaveTextContent(t)))
  return coluna
}

const fila = () => screen.getByRole('region', { name: 'Manutenção da frota' })
const linhaDaFila = (tipo: string) => within(fila()).findByRole('row', { name: new RegExp(tipo) })

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 10, 12, 10, 0))
})
afterEach(() => vi.useRealTimers())

describe('DashboardPage — KPIs', () => {
  it('título, frota agora e manutenção', async () => {
    montar()
    expect(screen.getByRole('heading', { name: 'Visão geral da frota' })).toBeInTheDocument()
    await esperarColuna('Frota agora', '1 de 2 em rota', 'Disponíveis1', 'Manutenção atrasada2', 'Vencendo1')
  })

  it('custo do mês sem centavos, com o valor cheio no title e a variação contra o mesmo trecho do mês passado', async () => {
    montar()
    const coluna = await esperarColuna('Custo do mês', 'R$ 12.000', 'Combustível', 'vs. 1 a 12 de out.', '+20%')
    expect(within(coluna).getByTitle(/^R\$\s12\.000,00$/)).toBeInTheDocument()
  })

  it('sem custo no mesmo trecho do mês passado, não inventa variação', async () => {
    montar({ custoComparacao: fabricarResumoCustos({ totalAbastecimento: 0, totalManutencao: 0, totalDespesa: 0 }) })
    await esperarColuna('Custo do mês', 'vs. 1 a 12 de out.nada lançado')
  })

  it('km rodado, R$/km e consumo, com o km do odômetro à parte', async () => {
    montar()
    await esperarColuna('Km rodado', '2.000 km', 'Custo por kmR$ 0,4567', 'Consumo médio8,5 km/l', 'Rodado pelo odômetro3.100 km')
    await esperarColuna('Frota agora', 'Rotas encerradas no mês4')
  })

  it('pede os três recortes de custo e as rotas abertas', async () => {
    const { custos, rotasAtivas, kmDoMes } = montar()
    await esperarColuna('Custo do mês', 'R$ 12.000')
    expect(custos.map((c) => c.params).sort((a, b) => a.de.localeCompare(b.de))).toEqual([SEMESTRE, COMPARACAO, MES])
    expect(rotasAtivas[0].params).toMatchObject({ ativo: 'true', pagina: '1', tamanhoPagina: '100' })
    expect(kmDoMes[0].params).toEqual(MES)
  })
})

describe('DashboardPage — manutenção da frota', () => {
  it('lista da mais urgente para a menos, dizendo por que cada uma pede ação', async () => {
    montar()
    expect(await linhaDaFila('Troca de óleo')).toHaveTextContent('320 km em atraso')
    expect(await linhaDaFila('Revisão de freios')).toHaveTextContent('prazo venceu em 05/11/2026')
    expect(await linhaDaFila('Alinhamento')).toHaveTextContent('faltam 400 km')
    const tipos = within(fila()).getAllByRole('row').map((l) => l.textContent ?? '')
    const posicao = (tipo: string) => tipos.findIndex((t) => t.includes(tipo))
    expect(posicao('Troca de óleo')).toBeLessThan(posicao('Alinhamento'))
    expect(posicao('Alinhamento')).toBeLessThan(posicao('Troca de filtros'))
    expect(fila()).toHaveTextContent('3manutenções pedem ação agora')
  })

  it('a pílula filtra a lista', async () => {
    const { user } = montar()
    await linhaDaFila('Troca de óleo')
    await user.click(within(fila()).getByRole('button', { name: /^Vencendo/ }))
    expect(within(fila()).queryByText('Troca de óleo')).not.toBeInTheDocument()
    expect(within(fila()).getByText('Alinhamento')).toBeInTheDocument()
  })

  it('quem agenda manutenção conclui ou replaneja daqui; o Operador só lê', async () => {
    const { unmount } = montar()
    expect(within(await linhaDaFila('Troca de óleo')).getByRole('link', { name: /^Concluir/ })).toHaveAttribute('href', '/manutencoes')
    expect(within(await linhaDaFila('Troca de filtros')).getByRole('link', { name: /^Replanejar/ })).toBeInTheDocument()
    unmount()

    montar({ papel: 'Operador' })
    await linhaDaFila('Troca de óleo')
    expect(within(fila()).queryByRole('link', { name: /^Concluir/ })).not.toBeInTheDocument()
  })

  it('avisa quando a manutenção vence antes do fim da rota aberta', async () => {
    const curta = fabricarManutencao({ id: 9, veiculoId: 2, veiculoPlaca: 'ABC1D02', tipoManutencaoNome: 'Troca de óleo', atrasada: false, kmRestantes: 40 })
    montar({
      manutencoes: { atrasadas: 0, vencendo: 1, urgentes: [curta] },
      rotas: [{ ...ROTAS[1], codigoVeiculo: 2 }],
    })
    expect(await screen.findByText('Vai vencer no meio da rota')).toBeInTheDocument()
    expect(fila()).toHaveTextContent('O ABC1D02 saiu para Itajaí, trajeto de 47 km, e faltam só 40 km')
  })

  it('sem nada atrasado nem vencendo, "Tudo em dia"', async () => {
    montar({ manutencoes: { atrasadas: 0, vencendo: 0, urgentes: [] } })
    expect(await within(fila()).findByText('Tudo em dia')).toBeInTheDocument()
  })

  it('se a consulta falha, diz isso em vez de "Tudo em dia"', async () => {
    montar({ manutencoesFalham: true })
    expect(await within(fila()).findByText(/Erro interno\.|Não foi possível carregar as manutenções\./)).toBeInTheDocument()
    expect(within(fila()).queryByText('Tudo em dia')).not.toBeInTheDocument()
  })
})

describe('DashboardPage — rotas e ranking', () => {
  it('rotas em andamento com a estimativa do traçado e a tag da esquecida', async () => {
    montar()
    const rotas = screen.getByRole('region', { name: 'Rotas em andamento' })
    expect(await within(rotas).findByRole('row', { name: /João Pereira/ })).toHaveTextContent('há 3 dias')
    expect(within(rotas).getByRole('row', { name: /Carla Souza/ })).toHaveTextContent('47 km · 48 min')
    expect(within(rotas).getByRole('link', { name: 'Ver rotas' })).toHaveAttribute('href', '/rotas')
  })

  it('mais de cinco rotas abertas mostram só cinco, com "Ver todas"', async () => {
    const muitas = Array.from({ length: 7 }, (_, i) => fabricarRota({ id: 100 + i, nomeMotorista: `Pessoa ${i}`, dataInicio: '2026-11-12T00:00:00' }))
    montar({ rotas: muitas })
    const rotas = screen.getByRole('region', { name: 'Rotas em andamento' })
    expect(await within(rotas).findByRole('link', { name: 'Ver todas (7)' })).toBeInTheDocument()
    expect(within(rotas).getAllByRole('row')).toHaveLength(6)
  })

  it('a rota esquecida aparece mesmo quando o servidor a manda por último', async () => {
    const recentes = Array.from({ length: 6 }, (_, i) => fabricarRota({ id: 100 + i, nomeMotorista: `Pessoa ${i}`, dataInicio: '2026-11-12T00:00:00' }))
    montar({ rotas: [...recentes, ROTAS[0]] })
    const rotas = screen.getByRole('region', { name: 'Rotas em andamento' })
    const primeira = (await within(rotas).findByRole('row', { name: /João Pereira/ }))
    expect(within(rotas).getAllByRole('row')[1]).toBe(primeira)
  })

  it('sem rota aberta', async () => {
    montar({ rotas: [] })
    expect(await screen.findByText('Nenhuma rota em andamento.')).toBeInTheDocument()
  })

  it('o ranking mostra os veículos com custo, do maior para o menor, sem o que não custou', async () => {
    montar()
    const ranking = screen.getByRole('region', { name: 'Mais custaram no mês' })
    await within(ranking).findByText('ABC1D01')
    const linhas = within(ranking).getAllByRole('listitem').map((l) => l.textContent)
    expect(linhas).toHaveLength(2)
    expect(linhas[0]).toContain('ABC1D01')
    expect(linhas[1]).toContain('ABC1D02')
  })

  it('sem custo no mês, o ranking diz isso', async () => {
    montar({ custoDoMes: fabricarResumoCustos({ porVeiculo: [] }) })
    expect(await screen.findByText('Nenhum custo lançado no mês.')).toBeInTheDocument()
  })

  it('o painel dos últimos 6 meses aparece com o semestre completo', async () => {
    montar()
    expect(await screen.findByRole('heading', { name: 'Custo dos últimos 6 meses' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /^Junho de 2026: sem registros$/ })).toBeInTheDocument()
    expect(screen.getByText(porTextoCompleto(/^Novembro de 2026$/))).toBeInTheDocument()
  })

  it('"Atualizar" refaz as oito consultas', async () => {
    const { user, custos, resumoManutencoes, pendentes } = montar()
    await esperarColuna('Custo do mês', 'R$ 12.000')
    await waitFor(() => expect(screen.getByRole('button', { name: 'Atualizar' })).toBeEnabled())
    await user.click(screen.getByRole('button', { name: 'Atualizar' }))
    await waitFor(() => expect(custos).toHaveLength(6))
    expect(resumoManutencoes).toHaveLength(2)
    expect(pendentes).toHaveLength(2)
  })
})

describe('DashboardPage — documentos', () => {
  const bloco = () => screen.findByRole('region', { name: 'Documentos vencidos ou vencendo' })

  it('lista os urgentes e diz quantos há ao todo', async () => {
    capturar(
      'get',
      '/documento/resumo',
      responderJson({
        vencidos: 1,
        vencendo: 6,
        urgentes: [fabricarDocumento({ tipo: 'Cnh', motoristaNome: 'João Pereira', situacao: 'Vencido', diasRestantes: -3 })],
      }),
    )
    montar()
    const linha = within(await bloco()).getByRole('row', { name: /João Pereira/ })
    expect(linha).toHaveTextContent('CNH')
    expect(linha).toHaveTextContent('venceu há 3 dias')
    expect(within(await bloco()).getByRole('link', { name: 'Ver todos (7)' })).toHaveAttribute('href', '/documentos')
  })

  it('sem nada a vencer, o bloco não aparece', async () => {
    const resumo = capturar('get', '/documento/resumo', responderJson({ vencidos: 0, vencendo: 0, urgentes: [] }))
    montar()
    await waitFor(() => expect(resumo).toHaveLength(1))
    expect(screen.queryByText('Documentos vencidos ou vencendo')).not.toBeInTheDocument()
  })

  it('a falha do resumo aparece, em vez de parecer que está tudo em dia', async () => {
    capturar('get', '/documento/resumo', responderErro(500, ['Erro interno.']))
    montar()
    expect(await screen.findByText('Não foi possível carregar os documentos a vencer.')).toBeInTheDocument()
  })
})
