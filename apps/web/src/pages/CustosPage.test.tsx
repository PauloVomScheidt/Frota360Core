import { screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { PontoAConferir, ResumoCustosResponse } from '../api/types'
import { capturar, responderErro, responderJson } from '../test/capturar'
import {
  fabricarCustoPorVeiculo,
  fabricarLancamentoCusto,
  fabricarResumoCustos,
  fabricarVeiculo,
  paginado,
} from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { CustosPage } from './CustosPage'

const RESUMO = fabricarResumoCustos({
  totalAbastecimento: 7200,
  totalManutencao: 3600,
  totalDespesa: 1200,
  quantidadeLancamentos: 37,
  kmTotal: 2000,
  custoPorKm: 0.4567,
  kmOdometroTotal: 3100,
  consumoMedio: 8.46,
  porVeiculo: [
    fabricarCustoPorVeiculo({ veiculoId: 1, veiculoPlaca: 'ABC1D01', veiculoNome: 'Caminhão 1', total: 9000, km: 1800 }),
    fabricarCustoPorVeiculo({
      veiculoId: 2,
      veiculoPlaca: 'ABC1D02',
      veiculoNome: 'Caminhão 2',
      totalAbastecimento: 0,
      totalManutencao: 0,
      totalDespesa: 0,
      total: 0,
      km: 0,
      custoPorKm: null,
      consumoMedio: null,
    }),
  ],
})

function montar(resumo: ResumoCustosResponse = RESUMO, pontos: PontoAConferir[] = []) {
  const conferencias = capturar('get', '/custo/conferencia', responderJson(pontos))
  const resumos = capturar('get', '/custo/resumo', responderJson(resumo))
  return { ...renderizar(<CustosPage />, { rota: '/custos', papel: 'Supervisor' }), resumos, conferencias }
}

/** Uma coluna do resumo, esperada até o servidor responder. */
async function esperarColuna(rotulo: string, ...textos: string[]) {
  const coluna = within(screen.getByRole('main')).getByRole('group', { name: rotulo })
  await waitFor(() => textos.forEach((t) => expect(coluna).toHaveTextContent(t)))
}

const totalChegou = () => esperarColuna('Custo total', 'R$ 12.000')
const verLancamentos = (placa: string) => screen.findByRole('button', { name: new RegExp(`^Ver lançamentos de .*${placa}`) })
/** Só as consultas da tabela e do resumo: o gráfico e a comparação usam o mesmo endpoint com outro período. */
const doRecorte = (resumos: { params: Record<string, string> }[], de: string | undefined) => resumos.filter((c) => c.params.de === de)

/** As opções dos filtros vêm de /veiculo e /motorista: escolher só depois que chegam. */
async function escolher(user: import('@testing-library/user-event').UserEvent, rotulo: string, opcao: string) {
  await screen.findByRole('option', { name: opcao })
  await user.selectOptions(screen.getByLabelText(rotulo), opcao)
}

const linha = (placa: string) => screen.findByRole('row', { name: new RegExp(placa) })

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 10, 12, 10, 0))
})
afterEach(() => vi.useRealTimers())

describe('CustosPage — KPIs', () => {
  it('o total vem do servidor, com o valor de cada origem', async () => {
    montar()
    expect(screen.getByRole('heading', { name: 'Custos' })).toBeInTheDocument()
    await esperarColuna('Custo total', 'R$ 12.000', 'CombustívelR$ 7.200,00', 'ManutençãoR$ 3.600,00', 'DespesasR$ 1.200,00')
    expect(screen.getByTitle(/^R\$\s12\.000,00$/)).toBeInTheDocument()
  })

  it('os dois km dizem de onde vêm: rotas encerradas e odômetro', async () => {
    montar()
    await esperarColuna('Custo por km', 'R$ 0,4567', 'Em rotas encerradas2.000 km', 'Lançamentos37')
    await esperarColuna('Consumo médio', '8,5 km/l', 'Pelo odômetro3.100 km')
  })

  it('período sem gasto e sem rota: R$/km e consumo ficam "—", nunca zero', async () => {
    montar(
      fabricarResumoCustos({
        totalAbastecimento: 0,
        totalManutencao: 0,
        totalDespesa: 0,
        quantidadeLancamentos: 0,
        custoPorKm: null,
        consumoMedio: null,
        porVeiculo: [],
      }),
    )
    await esperarColuna('Custo total', 'CombustívelR$ 0,00', 'nada lançado')
    await esperarColuna('Custo por km', '—')
    await esperarColuna('Consumo médio', '—')
    expect(await screen.findByText('Nenhum custo lançado no período escolhido.')).toBeInTheDocument()
  })

  it('abre no mês corrente, comparado com o mesmo trecho do mês passado, e o gráfico pede 6 meses', async () => {
    const { resumos } = montar()
    await totalChegou()
    await waitFor(() =>
      expect(new Set(resumos.map((c) => `${c.params.de} ${c.params.ate}`))).toEqual(
        new Set(['2026-11-01 2026-11-30', '2026-10-01 2026-10-12', '2026-06-01 2026-11-12']),
      ),
    )
  })

  it('falha ao somar aparece na tabela', async () => {
    capturar('get', '/custo/resumo', responderErro(500, ['Erro interno.']))
    renderizar(<CustosPage />, { papel: 'Admin' })
    expect(await screen.findByText(/Erro interno\.|Não foi possível carregar o resumo\./)).toBeInTheDocument()
  })
})

describe('CustosPage — por veículo', () => {
  it('lista cada veículo, inclusive o que rodou sem custo, com "—" no que não tem métrica', async () => {
    montar()
    expect(within(await linha('ABC1D01')).getAllByRole('cell')[4]).toHaveTextContent('R$ 9.000,00')
    const semCusto = within(await linha('ABC1D02')).getAllByRole('cell')
    expect(semCusto[4]).toHaveTextContent('R$ 0,00')
    expect(semCusto[6]).toHaveTextContent('—')
    expect(semCusto[7]).toHaveTextContent('—')
  })

  it('o nome do veículo abre os lançamentos do veículo com o recorte da tela, e "Fechar" fecha', async () => {
    const lancamentos = capturar(
      'get',
      '/custo',
      responderJson(paginado([fabricarLancamentoCusto({ categoria: 'Combustível', valor: 650 }), fabricarLancamentoCusto({ origem: 'Despesa', categoria: 'Pedágio', valor: 25.4, motoristaNome: null })])),
    )
    const { user } = montar()
    await user.click(await verLancamentos('ABC1D01'))

    const dialogo = screen.getByRole('dialog', { name: 'Lançamentos — ABC1D01' })
    expect(await within(dialogo).findByRole('row', { name: /Pedágio/ })).toHaveTextContent('Despesa')
    expect(lancamentos[0].params).toMatchObject({ veiculoId: '1', de: '2026-11-01', ate: '2026-11-30', pagina: '1' })

    expect(dialogo).toHaveTextContent('Total: R$ 9.000,00')

    await user.click(within(dialogo).getByRole('button', { name: 'Fechar' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('veículo sem lançamento no recorte diz isso no detalhe', async () => {
    capturar('get', '/custo', responderJson(paginado([])))
    const { user } = montar()
    await user.click(await verLancamentos('ABC1D02'))
    expect(await within(screen.getByRole('dialog')).findByText('Nenhum custo para os filtros escolhidos.')).toBeInTheDocument()
  })
})

describe('CustosPage — filtros e avisos', () => {
  it('filtrar por motorista vai para o servidor e acende os dois avisos', async () => {
    const { user, resumos } = montar()
    await totalChegou()
    await escolher(user, 'Motorista', 'João Pereira')

    await waitFor(() => expect(resumos.at(-1)?.params).toMatchObject({ motoristaId: '10' }))
    expect(screen.getByText(/Manutenção não é atribuída a motorista/)).toBeInTheDocument()
    expect(screen.getByText(/O consumo fica superestimado por motorista/)).toBeInTheDocument()
  })

  it('mudar o filtro fecha o detalhe aberto', async () => {
    capturar('get', '/custo', responderJson(paginado([])))
    const { user } = montar()
    await user.click(await verLancamentos('ABC1D01'))
    expect(screen.getByRole('dialog')).toBeInTheDocument()

    await user.selectOptions(screen.getByLabelText('Origem'), 'Manutenção')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('os pontos para conferir seguem o filtro e somem com motorista escolhido', async () => {
    const { user, conferencias } = montar(RESUMO, [
      { tipo: 'RotaAberta', quantidade: 1, texto: '1 rota de outro dia continua aberta.' },
      { tipo: 'AbastecimentoNaoConferido', quantidade: 2, texto: '2 abastecimentos fora do padrão.' },
    ])
    await escolher(user, 'Veículo', 'ABC1D02 — Caminhão 2')
    await waitFor(() => expect(conferencias.at(-1)?.params.veiculoId).toBe('2'))
    const { de, ate } = conferencias.at(-1)!.params

    await user.click(await screen.findByRole('button', { name: /^2 pontos para conferir/ }))
    const dialogo = within(screen.getByRole('dialog'))
    expect(dialogo.getByRole('link', { name: 'Ver rotas abertas' })).toHaveAttribute('href', '/rotas?aba=abertas')
    expect(dialogo.getByRole('link', { name: 'Ver abastecimentos para conferir' })).toHaveAttribute(
      'href',
      `/abastecimentos?aConferir=1&veiculo=2&de=${de}&ate=${ate}`,
    )
    await user.click(dialogo.getByRole('button', { name: 'Fechar janela' }))

    await user.selectOptions(screen.getByLabelText('Motorista'), screen.getAllByRole('option', { name: /João|Carla|Motorista|Ana/ })[0])
    await waitFor(() => expect(screen.queryByRole('button', { name: /pontos para conferir/ })).not.toBeInTheDocument())
  })

  it('"Limpar filtros" e "Atualizar" refazem a soma', async () => {
    const { user, resumos } = montar()
    await totalChegou()
    await escolher(user, 'Veículo', 'ABC1D02 — Caminhão 2')
    await waitFor(() => expect(resumos.at(-1)?.params.veiculoId).toBe('2'))

    await user.click(screen.getByRole('button', { name: 'Limpar filtros' }))
    await waitFor(() => expect(doRecorte(resumos, undefined).at(-1)?.params).toEqual({}))

    const antes = doRecorte(resumos, undefined).length
    await user.click(await screen.findByRole('button', { name: 'Atualizar' }))
    await waitFor(() => expect(doRecorte(resumos, undefined)).toHaveLength(antes + 1))
  })
})

describe('CustosPage — categoria', () => {
  it('filtra o resumo, limpa o veículo escolhido e só oferece os da categoria', async () => {
    capturar(
      'get',
      '/veiculo',
      responderJson([
        fabricarVeiculo({ id: 1, placa: 'ABC1D01', nomeVeiculo: 'Um', categoriaVeiculoId: 2 }),
        fabricarVeiculo({ id: 2, placa: 'ABC1D02', nomeVeiculo: 'Dois' }),
      ]),
    )
    const { user, resumos } = montar()
    await escolher(user, 'Veículo', 'ABC1D02 — Dois')
    await escolher(user, 'Categoria', 'Van e furgão')

    await waitFor(() => expect(resumos.at(-1)!.params).toMatchObject({ categoriaVeiculoId: '2' }))
    expect(resumos.at(-1)!.params).not.toHaveProperty('veiculoId')
    expect(screen.getByLabelText('Veículo')).toHaveValue('')
    expect(screen.queryByRole('option', { name: 'ABC1D02 — Dois' })).not.toBeInTheDocument()
    expect(screen.getByRole('option', { name: 'Toda a categoria' })).toBeInTheDocument()
  })
})
