import { screen, waitFor, within } from '@testing-library/react'
import type { UserEvent } from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Role } from '../api/types'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { fabricarManutencao, fabricarResumoCustos, fabricarTipoManutencao, fabricarVeiculo, paginado } from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { ManutencoesPage } from './ManutencoesPage'

const ATRASADA = fabricarManutencao({
  id: 1,
  tipoManutencaoNome: 'Troca de óleo',
  veiculoPlaca: 'ABC1D01',
  status: 'Pendente',
  atrasada: true,
  kmRestantes: -1320,
})
const VENCENDO = fabricarManutencao({
  id: 2,
  tipoManutencaoNome: 'Revisão de freios',
  veiculoPlaca: 'ABC1D01',
  status: 'Pendente',
  atrasada: false,
  kmRestantes: 500,
})
const PENDENTE = fabricarManutencao({
  id: 3,
  tipoManutencaoNome: 'Alinhamento',
  veiculoPlaca: 'ABC1D02',
  veiculoNome: 'Caminhão 2',
  quilometragemAtualVeiculo: 120_000,
  status: 'Pendente',
  atrasada: false,
  kmRestantes: 2000,
})
const CONCLUIDA = fabricarManutencao({
  id: 4,
  tipoManutencaoNome: 'Troca de pneus',
  veiculoPlaca: 'ABC1D02',
  status: 'Realizada',
  atrasada: false,
  kmRestantes: null,
  quilometragemRealizada: 118_000,
  dataRealizacao: '2026-10-20T00:00:00',
  custo: 3200,
})

function montar(papel: Role = 'Admin', rota = '/manutencoes') {
  // Como o servidor: por km previsto, sem nenhuma ordem de urgência.
  const lista = capturar('get', '/manutencao', ({ params }) =>
    responderJson(paginado(params.status === 'Realizada' ? [CONCLUIDA] : [PENDENTE, VENCENDO, ATRASADA]))(),
  )
  capturar('get', '/custo/resumo', responderJson(fabricarResumoCustos({ totalAbastecimento: 0, totalManutencao: 3200, totalDespesa: 0 })))
  capturar('get', '/manutencao/resumo', responderJson({ atrasadas: 1, vencendo: 1, urgentes: [] }))
  const tela = renderizar(<ManutencoesPage />, { rota, papel })
  return { ...tela, lista }
}

const linha = (tipo: string) => screen.findByRole('row', { name: new RegExp(tipo) })
const pilula = (nome: string) => within(screen.getByRole('group', { name: 'Situação' })).getByRole('button', { name: new RegExp(`^${nome}`) })
const abrirHistorico = (user: UserEvent) => user.click(pilula('Histórico'))
/** Só o que a tabela do histórico pediu: o resumo do topo também conta as concluídas do mês, com `tamanhoPagina` 1. */
const doHistorico = (lista: { params: Record<string, string> }[]) => lista.filter((c) => c.params.status === 'Realizada' && c.params.tamanhoPagina !== '1')

afterEach(() => vi.useRealTimers())

describe('ManutencoesPage — lote', () => {
  it.each<[Role, boolean]>([
    ['Admin', true],
    ['Supervisor', true],
    ['Operador', false],
    ['Motorista', false],
  ])('%s vê "Lançar em lote": %s', async (papel, ve) => {
    const { user } = montar(papel)
    await linha('Troca de óleo')
    const botao = screen.queryByRole('button', { name: 'Lançar em lote' })
    if (!ve) {
      expect(botao).not.toBeInTheDocument()
      return
    }
    await waitFor(() => expect(botao).toBeEnabled())
    await user.click(botao!)
    expect(screen.getByRole('dialog', { name: 'Lançar em lote' })).toBeInTheDocument()
  })
})

describe('ManutencoesPage — situação', () => {
  it.each([
    ['Troca de óleo', '1.320 km em atraso'],
    ['Revisão de freios', 'faltam 500 km'],
    ['Alinhamento', 'faltam 2.000 km'],
  ])('%s diz quanto falta: "%s"', async (tipo, andamento) => {
    montar()
    expect(await linha(tipo)).toHaveTextContent(andamento)
  })

  it('a fila sai da mais urgente para a menos, na ordem que o servidor não dá', async () => {
    montar()
    await linha('Troca de óleo')
    const textos = screen.getAllByRole('row').map((l) => l.textContent ?? '')
    const posicao = (tipo: string) => textos.findIndex((t) => t.includes(tipo))
    expect(posicao('Troca de óleo')).toBeLessThan(posicao('Revisão de freios'))
    expect(posicao('Revisão de freios')).toBeLessThan(posicao('Alinhamento'))
  })

  it.each([
    ['Atrasadas', 'Troca de óleo'],
    ['Vencendo', 'Revisão de freios'],
    ['Em dia', 'Alinhamento'],
  ])('a pílula "%s" mostra só %s', async (nome, tipo) => {
    const { user } = montar()
    await linha('Troca de óleo')
    await user.click(pilula(nome))
    for (const outro of ['Troca de óleo', 'Revisão de freios', 'Alinhamento']) {
      expect(screen.queryAllByRole('row', { name: new RegExp(outro) })).toHaveLength(outro === tipo ? 1 : 0)
    }
  })

  it('atrasada prevalece mesmo com km sobrando (vencida pelo prazo)', async () => {
    const vencida = fabricarManutencao({ tipoManutencaoNome: 'Lubrificação', atrasada: true, kmRestantes: 300, dataPrevista: '2026-11-05T00:00:00' })
    const { user } = montar()
    capturar('get', '/manutencao', responderJson(paginado([vencida])))
    await user.click(pilula('Atrasadas'))
    expect(await linha('Lubrificação')).toHaveTextContent('prazo venceu em 05/11/2026')
  })

  it('linha concluída não se conclui nem se replaneja, só se corrige', async () => {
    const { user } = montar()
    await abrirHistorico(user)
    const concluida = await linha('Troca de pneus')
    expect(concluida).toHaveTextContent('20/10/2026')
    expect(concluida).toHaveTextContent('118.000 km')
    expect(within(concluida).queryByRole('button', { name: 'Concluir' })).not.toBeInTheDocument()
    expect(within(concluida).queryByRole('button', { name: /^Editar/ })).not.toBeInTheDocument()
    expect(within(concluida).getByRole('button', { name: 'Corrigir' })).toBeInTheDocument()
    expect(within(concluida).getByRole('button', { name: /^Excluir/ })).toBeInTheDocument()
  })

  it('a gestão vê o custo', async () => {
    const { user } = montar('Supervisor')
    expect(await screen.findByRole('heading', { name: 'Custo de manutenção' })).toBeInTheDocument()
    await abrirHistorico(user)
    expect(await screen.findByRole('columnheader', { name: 'Custo' })).toBeInTheDocument()
    expect(within(await linha('Troca de pneus')).getByText(/R\$\s3\.200,00/)).toBeInTheDocument()
  })

  it('o motorista lê a lista sem a coluna de custo e sem nenhuma ação', async () => {
    const { user } = montar('Motorista')
    await linha('Troca de óleo')
    expect(screen.queryByRole('heading', { name: 'Custo de manutenção' })).not.toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: /Aç/ })).not.toBeInTheDocument()
    await abrirHistorico(user)
    await linha('Troca de pneus')
    expect(screen.queryByRole('columnheader', { name: 'Custo' })).not.toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: 'Ações' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Nova manutenção' })).not.toBeInTheDocument()
  })
})

describe('ManutencoesPage — excluir só para quem pode.excluir', () => {
  it.each<[Role, boolean]>([
    ['Admin', true],
    ['Supervisor', true],
    ['Operador', false],
    ['Motorista', false],
  ])('%s: botão excluir visível = %s', async (papel, visivel) => {
    montar(papel)
    await linha('Troca de óleo')
    expect(screen.queryAllByRole('button', { name: /^Excluir a manutenção/ })).toHaveLength(visivel ? 3 : 0)
  })

  it('exclui depois de confirmar', async () => {
    const excluir = capturar('delete', '/manutencao/:id')
    const { user, lista } = montar()
    await user.click(within(await linha('Alinhamento')).getByRole('button', { name: /^Excluir/ }))
    await user.click(within(screen.getByRole('alertdialog', { name: 'Excluir manutenção' })).getByRole('button', { name: 'Excluir' }))

    await waitFor(() => expect(excluir).toHaveLength(1))
    expect(excluir[0].url.pathname).toMatch(/\/manutencao\/3$/)
    await waitFor(() => expect(lista.length).toBeGreaterThan(1))
  })

  it('um 422 na exclusão aparece literal', async () => {
    const mensagem = 'Manutenção concluída com custo não pode ser excluída.'
    capturar('delete', '/manutencao/:id', responderErro(422, [mensagem]))
    const { user } = montar()
    await abrirHistorico(user)
    await user.click(within(await linha('Troca de pneus')).getByRole('button', { name: /^Excluir/ }))
    const confirmacao = screen.getByRole('alertdialog')
    await user.click(within(confirmacao).getByRole('button', { name: 'Excluir' }))
    expect(await within(confirmacao).findByText(mensagem)).toBeInTheDocument()
  })
})

describe('ManutencoesPage — concluir', () => {
  async function abrirConclusao(user: UserEvent) {
    await user.click(within(await linha('Alinhamento')).getByRole('button', { name: 'Concluir' }))
    return screen.getByRole('dialog', { name: 'Concluir manutenção' })
  }

  it('abre com o km atual do veículo e a data de hoje', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 10, 12, 10, 0))
    const { user } = montar()
    const dialogo = await abrirConclusao(user)

    expect(within(dialogo).getByLabelText('Quilometragem realizada')).toHaveValue(120_000)
    expect(within(dialogo).getByLabelText('Data da realização')).toHaveValue('2026-11-12')
  })

  it('envia km, data, custo e observação, e recarrega a lista', async () => {
    const concluir = capturar('post', '/manutencao/:id/concluir', responderJson(CONCLUIDA))
    const { user, lista } = montar()
    const dialogo = await abrirConclusao(user)

    await user.clear(within(dialogo).getByLabelText('Quilometragem realizada'))
    await user.type(within(dialogo).getByLabelText('Quilometragem realizada'), '120350')
    await user.type(within(dialogo).getByLabelText('Custo (opcional)'), '45050')
    await user.type(within(dialogo).getByLabelText('Observação (opcional)'), '  trocado filtro junto  ')
    await user.click(within(dialogo).getByRole('button', { name: 'Concluir' }))

    await waitFor(() => expect(concluir).toHaveLength(1))
    expect(concluir[0].url.pathname).toMatch(/\/manutencao\/3\/concluir$/)
    expect(concluir[0].corpo).toMatchObject({
      quilometragemRealizada: 120_350,
      custo: 450.5,
      observacao: 'trocado filtro junto',
    })
    expect(concluir[0].corpo?.dataRealizacao).toMatch(/^\d{4}-\d{2}-\d{2}$/)
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    await waitFor(() => expect(lista.length).toBeGreaterThan(1))
  })

  it('custo em branco vai como null — não é custo zero', async () => {
    const concluir = capturar('post', '/manutencao/:id/concluir', responderJson(CONCLUIDA))
    const { user } = montar()
    const dialogo = await abrirConclusao(user)
    await user.click(within(dialogo).getByRole('button', { name: 'Concluir' }))

    await waitFor(() => expect(concluir).toHaveLength(1))
    expect(concluir[0].corpo).toMatchObject({ custo: null, observacao: null })
  })

  it('um 422 na conclusão aparece literal e mantém o diálogo aberto', async () => {
    const mensagem = 'A quilometragem realizada não pode ser menor que a do último registro do veículo.'
    capturar('post', '/manutencao/:id/concluir', responderErro(422, [mensagem]))
    const { user } = montar()
    const dialogo = await abrirConclusao(user)
    await user.click(within(dialogo).getByRole('button', { name: 'Concluir' }))

    expect(await within(dialogo).findByText(mensagem)).toBeInTheDocument()
  })

  it('cancelar fecha sem enviar nada', async () => {
    const { user } = montar()
    const dialogo = await abrirConclusao(user)
    await user.click(within(dialogo).getByRole('button', { name: 'Cancelar' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })
})

describe('ManutencoesPage — corrigir a conclusão', () => {
  async function abrirCorrecao(user: UserEvent) {
    await abrirHistorico(user)
    await user.click(within(await linha('Troca de pneus')).getByRole('button', { name: 'Corrigir' }))
    return screen.getByRole('dialog', { name: 'Corrigir conclusão' })
  }

  it.each<[Role, boolean]>([
    ['Admin', true],
    ['Supervisor', true],
    ['Operador', false],
    ['Motorista', false],
  ])('%s: botão corrigir visível = %s, e nunca em linha pendente', async (papel, visivel) => {
    const { user } = montar(papel)
    await linha('Troca de óleo')
    expect(screen.queryByRole('button', { name: 'Corrigir' })).not.toBeInTheDocument()
    await abrirHistorico(user)
    await linha('Troca de pneus')
    expect(screen.queryAllByRole('button', { name: 'Corrigir' })).toHaveLength(visivel ? 1 : 0)
  })

  it('abre com os dados da conclusão, não com os do veículo hoje', async () => {
    const { user } = montar()
    const dialogo = await abrirCorrecao(user)

    expect(within(dialogo).getByLabelText('Quilometragem realizada')).toHaveValue(118_000)
    expect(within(dialogo).getByLabelText('Data da realização')).toHaveValue('2026-10-20')
    expect(within(dialogo).getByLabelText('Custo (opcional)')).toHaveValue('3.200,00')
  })

  it('salva pelo PUT da conclusão e recarrega manutenções, veículos e custos', async () => {
    const corrigir = capturar('put', '/manutencao/:id/conclusao', responderJson(CONCLUIDA))
    const { user, lista } = montar()
    const veiculos = capturar('get', '/veiculo', responderJson([]))
    const custos = capturar('get', '/custo/resumo', responderJson(fabricarResumoCustos()))
    const dialogo = await abrirCorrecao(user)
    const antes = { lista: doHistorico(lista).length, veiculos: veiculos.length, custos: custos.length }

    const custo = within(dialogo).getByLabelText('Custo (opcional)')
    await user.clear(custo)
    await user.type(custo, '45050')
    await user.click(within(dialogo).getByRole('button', { name: 'Salvar alterações' }))

    await waitFor(() => expect(corrigir).toHaveLength(1))
    expect(corrigir[0].url.pathname).toMatch(/\/manutencao\/4\/conclusao$/)
    expect(corrigir[0].corpo).toMatchObject({ quilometragemRealizada: 118_000, dataRealizacao: '2026-10-20', custo: 450.5 })
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    await waitFor(() => {
      expect(doHistorico(lista).length).toBeGreaterThan(antes.lista)
      expect(veiculos.length).toBeGreaterThan(antes.veiculos)
      expect(custos.length).toBeGreaterThan(antes.custos)
    })
  })

  it('um 422 na correção aparece literal', async () => {
    const mensagem = 'Só é possível corrigir uma manutenção concluída.'
    capturar('put', '/manutencao/:id/conclusao', responderErro(422, [mensagem]))
    const { user } = montar()
    const dialogo = await abrirCorrecao(user)
    await user.click(within(dialogo).getByRole('button', { name: 'Salvar alterações' }))

    expect(await within(dialogo).findByText(mensagem)).toBeInTheDocument()
  })
})

describe('ManutencoesPage — agendar e editar', () => {
  async function abrirNova(user: UserEvent) {
    await user.click(await screen.findByRole('button', { name: 'Nova manutenção' }))
    return screen.getByRole('dialog', { name: 'Nova manutenção' })
  }

  it('sem registro anterior, sugere o próximo múltiplo do intervalo e diz de onde veio', async () => {
    capturar('get', '/veiculo', responderJson([fabricarVeiculo({ id: 9, nomeVeiculo: 'Caminhão 9', placa: 'ABC1D09', quilometragem: 9_999 })]))
    const { user } = montar()
    await screen.findByRole('option', { name: /ABC1D09/ })
    const dialogo = await abrirNova(user)
    const km = within(dialogo).getByLabelText('Quilometragem prevista')

    await user.selectOptions(within(dialogo).getByLabelText('Veículo'), 'ABC1D09 — Caminhão 9 (9.999 km)')
    await user.selectOptions(within(dialogo).getByLabelText('Tipo'), 'Troca de óleo (a cada 10.000 km)')
    await waitFor(() => expect(km).toHaveValue(10_000))
    expect(dialogo).toHaveTextContent('Sem registro desta manutenção neste veículo: próximo múltiplo de 10.000 km no odômetro.')

    await user.selectOptions(within(dialogo).getByLabelText('Tipo'), 'Revisão de freios (a cada 30.000 km)')
    await waitFor(() => expect(km).toHaveValue(30_000))
  })

  it('com registro anterior, conta da última execução', async () => {
    const ultima = capturar(
      'get',
      '/manutencao/ultima',
      responderJson({ quilometragemRealizada: 45_300, dataRealizacao: '2026-10-20T00:00:00' }),
    )
    const { user } = montar()
    const dialogo = await abrirNova(user)
    await user.selectOptions(within(dialogo).getByLabelText('Veículo'), 'ABC1D01 — Caminhão 1 (50.000 km)')
    await user.selectOptions(within(dialogo).getByLabelText('Tipo'), 'Troca de óleo (a cada 10.000 km)')

    await waitFor(() => expect(within(dialogo).getByLabelText('Quilometragem prevista')).toHaveValue(55_300))
    expect(ultima[0].params).toEqual({ veiculoId: '1', tipoManutencaoId: '1' })
    expect(dialogo).toHaveTextContent('Sugestão a partir da última, feita aos 45.300 km em 20/10/2026.')
  })

  it('a sugestão nunca sobrescreve um km digitado à mão', async () => {
    const { user } = montar()
    const dialogo = await abrirNova(user)
    const km = within(dialogo).getByLabelText('Quilometragem prevista')

    await user.selectOptions(within(dialogo).getByLabelText('Veículo'), 'ABC1D01 — Caminhão 1 (50.000 km)')
    await user.selectOptions(within(dialogo).getByLabelText('Tipo'), 'Troca de óleo (a cada 10.000 km)')
    await user.clear(km)
    await user.type(km, '55000')
    await user.selectOptions(within(dialogo).getByLabelText('Veículo'), 'ABC1D02 — Caminhão 2 (120.000 km)')

    expect(km).toHaveValue(55_000)
  })

  it('agenda com o corpo esperado', async () => {
    const criar = capturar('post', '/manutencao', responderJson(PENDENTE))
    const { user } = montar()
    const dialogo = await abrirNova(user)

    await user.selectOptions(within(dialogo).getByLabelText('Veículo'), 'ABC1D02 — Caminhão 2 (120.000 km)')
    await user.selectOptions(within(dialogo).getByLabelText('Tipo'), 'Revisão de freios (a cada 30.000 km)')
    await waitFor(() => expect(within(dialogo).getByLabelText('Quilometragem prevista')).toHaveValue(120_000))
    await user.type(within(dialogo).getByLabelText('Observação (opcional)'), 'Levar pastilhas')
    await user.click(within(dialogo).getByRole('button', { name: 'Agendar' }))

    await waitFor(() => expect(criar).toHaveLength(1))
    expect(criar[0].corpo).toEqual({
      veiculoId: 2,
      tipoManutencaoId: 2,
      quilometragemPrevista: 120_000,
      dataPrevista: null,
      observacao: 'Levar pastilhas',
    })
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('um 422 no agendamento aparece literal', async () => {
    const mensagem = 'O tipo de manutenção informado está inativo.'
    capturar('post', '/manutencao', responderErro(422, [mensagem]))
    const { user } = montar()
    const dialogo = await abrirNova(user)
    await user.selectOptions(within(dialogo).getByLabelText('Veículo'), 'ABC1D01 — Caminhão 1 (50.000 km)')
    await user.selectOptions(within(dialogo).getByLabelText('Tipo'), 'Troca de óleo (a cada 10.000 km)')
    await waitFor(() => expect(within(dialogo).getByLabelText('Quilometragem prevista')).toHaveValue(50_000))
    await user.click(within(dialogo).getByRole('button', { name: 'Agendar' }))

    expect(await within(dialogo).findByText(mensagem)).toBeInTheDocument()
  })

  it('editar replaneja a pendência pelo PUT', async () => {
    const atualizar = capturar('put', '/manutencao/:id', responderJson(VENCENDO))
    const { user } = montar()
    await user.click(within(await linha('Revisão de freios')).getByRole('button', { name: /^Editar/ }))
    const dialogo = screen.getByRole('dialog', { name: 'Editar manutenção' })

    const km = within(dialogo).getByLabelText('Quilometragem prevista')
    expect(km).toHaveValue(60_000)
    await user.clear(km)
    await user.type(km, '61000')
    await user.click(within(dialogo).getByRole('button', { name: 'Salvar alterações' }))

    await waitFor(() => expect(atualizar).toHaveLength(1))
    expect(atualizar[0].url.pathname).toMatch(/\/manutencao\/2$/)
    expect(atualizar[0].corpo).toMatchObject({ veiculoId: 1, tipoManutencaoId: 1, quilometragemPrevista: 61_000 })
  })

  it('sem tipo ativo, a tela explica e não deixa agendar', async () => {
    capturar('get', '/tipomanutencao', responderJson([]))
    montar('Admin')
    expect(await screen.findByText('Nenhum tipo de manutenção ativo.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Cadastre o primeiro tipo' })).toHaveAttribute('href', '/tipos-manutencao')
    expect(screen.getByRole('button', { name: 'Nova manutenção' })).toBeDisabled()
  })

  it('sem tipo ativo, quem não mantém o catálogo é orientado a pedir', async () => {
    capturar('get', '/tipomanutencao', responderJson([]))
    montar('Operador')
    expect(await screen.findByText(/Peça a um administrador ou supervisor/)).toBeInTheDocument()
  })
})

describe('ManutencoesPage — filtros', () => {
  it('o histórico pede as concluídas ao servidor, desde a página 1', async () => {
    const { user, lista } = montar()
    await linha('Troca de óleo')
    expect(doHistorico(lista)).toHaveLength(0)
    await abrirHistorico(user)
    await waitFor(() => expect(doHistorico(lista).at(-1)?.params).toMatchObject({ status: 'Realizada', pagina: '1' }))
  })

  it('o período só existe no histórico, e "Limpar filtros" o desfaz', async () => {
    const { user, lista } = montar()
    await linha('Troca de óleo')
    expect(screen.queryByLabelText('Período')).not.toBeInTheDocument()

    await abrirHistorico(user)
    await user.selectOptions(screen.getByLabelText('Período'), 'Este mês')
    await waitFor(() => expect(doHistorico(lista).at(-1)?.params.de).toBeDefined())

    await user.click(screen.getByRole('button', { name: 'Limpar filtros' }))
    await waitFor(() => expect(doHistorico(lista).at(-1)?.params.de).toBeUndefined())
  })

  it('filtrar por veículo manda o veiculoId', async () => {
    const { user, lista } = montar()
    await linha('Troca de óleo')
    await user.selectOptions(screen.getByLabelText('Filtrar por veículo'), 'ABC1D02 — Caminhão 2')
    await waitFor(() => expect(lista.some((c) => c.params.veiculoId === '2')).toBe(true))
  })
})

describe('ManutencoesPage — próxima manutenção ao concluir', () => {
  const OLEO = fabricarTipoManutencao({ id: 7, nome: 'Troca de óleo', intervaloKm: 10_000, intervaloMeses: 6 })
  const DO_OLEO = fabricarManutencao({
    id: 9,
    veiculoId: 1,
    tipoManutencaoId: 7,
    tipoManutencaoNome: 'Troca de óleo',
    quilometragemAtualVeiculo: 50_000,
    status: 'Pendente',
  })

  async function abrir({ tipo = OLEO, pendentes = [DO_OLEO], veiculoAtivo = true } = {}) {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 7, 31, 10, 0))
    const tela = montar()
    capturar('get', '/tipomanutencao', responderJson(tipo.ativo ? [tipo] : []))
    capturar('get', '/veiculo', responderJson([fabricarVeiculo({ id: 1, ativo: veiculoAtivo })]))
    capturar('get', '/manutencao', responderJson(paginado(pendentes)))
    const concluir = capturar('post', '/manutencao/:id/concluir', responderJson(CONCLUIDA))
    const [primeira] = await screen.findAllByRole('row', { name: /Troca de óleo/ })
    await tela.user.click(within(primeira).getByRole('button', { name: 'Concluir' }))
    const dialogo = screen.getByRole('dialog', { name: 'Concluir manutenção' })
    const confirmar = async () => {
      await tela.user.click(within(dialogo).getByRole('button', { name: 'Concluir' }))
      await waitFor(() => expect(concluir).toHaveLength(1))
      return concluir[0].corpo
    }
    return { ...tela, dialogo, confirmar }
  }

  const agendar = (dialogo: HTMLElement) => within(dialogo).findByRole('checkbox', { name: 'Agendar a próxima ao concluir' })

  it('já vem marcada, com km e prazo a partir do que foi executado', async () => {
    const { user, dialogo, confirmar } = await abrir()
    expect(await agendar(dialogo)).toBeChecked()
    expect(within(dialogo).getByLabelText('Quilometragem da próxima')).toHaveValue(60_000)
    expect(within(dialogo).getByLabelText('Prazo da próxima')).toHaveValue('2027-02-28')

    const realizada = within(dialogo).getByLabelText('Quilometragem realizada')
    await user.clear(realizada)
    await user.type(realizada, '50300')

    expect((await confirmar())?.proxima).toEqual({ quilometragemPrevista: 60_300, dataPrevista: '2027-02-28' })
  })

  it('o que o usuário digitou não é mais recalculado', async () => {
    const { user, dialogo, confirmar } = await abrir()
    await agendar(dialogo)
    const km = within(dialogo).getByLabelText('Quilometragem da próxima')
    await user.clear(km)
    await user.type(km, '58000')
    const prazo = within(dialogo).getByLabelText('Prazo da próxima')
    await user.clear(prazo)
    await user.type(prazo, '2027-03-15')
    await user.type(within(dialogo).getByLabelText('Quilometragem realizada'), '{backspace}1')

    expect((await confirmar())?.proxima).toEqual({ quilometragemPrevista: 58_000, dataPrevista: '2027-03-15' })
  })

  it('tipo que vence só por tempo agenda a próxima sem quilometragem', async () => {
    const { dialogo, confirmar } = await abrir({ tipo: { ...OLEO, intervaloKm: null } })
    await agendar(dialogo)
    expect(within(dialogo).getByLabelText('Quilometragem da próxima (opcional)')).not.toBeRequired()
    expect((await confirmar())?.proxima).toEqual({ quilometragemPrevista: null, dataPrevista: '2027-02-28' })
  })

  it('recusar conclui sem mandar a próxima', async () => {
    const { user, dialogo, confirmar } = await abrir()
    await user.click(await agendar(dialogo))
    expect(within(dialogo).queryByLabelText('Quilometragem da próxima')).not.toBeInTheDocument()
    expect(await confirmar()).not.toHaveProperty('proxima')
  })

  it('tipo sem intervalo vem desmarcado', async () => {
    const { dialogo } = await abrir({ tipo: { ...OLEO, intervaloKm: null, intervaloMeses: null } })
    expect(await agendar(dialogo)).not.toBeChecked()
  })

  it('com a mesma manutenção já agendada, avisa e vem desmarcado', async () => {
    const outra = { ...DO_OLEO, id: 10, quilometragemPrevista: 70_000, dataPrevista: null }
    const { dialogo } = await abrir({ pendentes: [DO_OLEO, outra] })
    expect(await within(dialogo).findByText(/já tem a mesma manutenção agendada aos 70\.000 km/)).toBeInTheDocument()
    expect(await agendar(dialogo)).not.toBeChecked()
  })

  it.each([
    ['tipo aposentado', { tipo: { ...OLEO, ativo: false } }],
    ['veículo inativo', { veiculoAtivo: false }],
  ])('%s: não oferece a próxima, e conclui normalmente', async (_, cenario) => {
    const { dialogo, confirmar } = await abrir(cenario)
    expect(await confirmar()).not.toHaveProperty('proxima')
    expect(within(dialogo).queryByRole('checkbox')).not.toBeInTheDocument()
  })

  it('bateria se agenda só com o prazo, sem inventar quilometragem', async () => {
    const criar = capturar('post', '/manutencao', responderJson(DO_OLEO))
    const { user } = montar()
    capturar('get', '/tipomanutencao', responderJson([fabricarTipoManutencao({ id: 8, nome: 'Bateria', intervaloKm: null, intervaloMeses: 24 })]))
    await user.click(await screen.findByRole('button', { name: 'Nova manutenção' }))
    const dialogo = screen.getByRole('dialog', { name: 'Nova manutenção' })
    await user.selectOptions(within(dialogo).getByLabelText('Veículo'), '1')
    await user.selectOptions(await within(dialogo).findByLabelText('Tipo'), 'Bateria (a cada 24 meses)')
    expect(within(dialogo).getByLabelText('Quilometragem prevista (opcional)')).not.toBeRequired()
    const prazo = within(dialogo).getByLabelText('Prazo')
    expect(prazo).toBeRequired()
    await waitFor(() => expect(prazo).not.toHaveValue(''))
    await user.click(within(dialogo).getByRole('button', { name: 'Agendar' }))

    await waitFor(() => expect(criar).toHaveLength(1))
    expect(criar[0].corpo).toMatchObject({ quilometragemPrevista: null, dataPrevista: expect.any(String) })
  })

  it('pendente sem quilometragem mostra o prazo e abre a edição com o km vazio', async () => {
    const bateria = fabricarManutencao({
      id: 20, tipoManutencaoNome: 'Bateria', quilometragemPrevista: null, kmRestantes: null,
      dataPrevista: '2028-01-03T00:00:00', diasRestantes: 400, atrasada: false,
    })
    const { user } = montar()
    capturar('get', '/manutencao', responderJson(paginado([bateria])))
    const naTabela = await screen.findByRole('row', { name: /Bateria/ })
    expect(naTabela).toHaveTextContent('até 03/01/2028')
    expect(naTabela).toHaveTextContent('vence em 400 dias')
    await user.click(within(naTabela).getByRole('button', { name: /^Editar/ }))
    expect(within(screen.getByRole('dialog')).getByLabelText(/^Quilometragem prevista/)).toHaveValue(null)
  })

  it('no agendamento o prazo sugerido acompanha o tipo', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date(2026, 10, 12, 10, 0))
    capturar('get', '/tipomanutencao', responderJson([OLEO, fabricarTipoManutencao({ id: 8, nome: 'Pneus', intervaloKm: 40_000 })]))
    const { user } = montar()
    await user.click(await screen.findByRole('button', { name: 'Nova manutenção' }))
    const dialogo = screen.getByRole('dialog', { name: 'Nova manutenção' })
    await user.selectOptions(within(dialogo).getByLabelText('Veículo'), '1')
    await user.selectOptions(within(dialogo).getByLabelText('Tipo'), 'Troca de óleo (a cada 10.000 km ou 6 meses)')
    await waitFor(() => expect(within(dialogo).getByLabelText('Prazo')).toHaveValue('2027-05-12'))
    await user.selectOptions(within(dialogo).getByLabelText('Tipo'), 'Pneus (a cada 40.000 km)')
    await waitFor(() => expect(within(dialogo).getByLabelText('Quilometragem prevista')).toHaveValue(80_000))
    expect(within(dialogo).getByLabelText('Prazo (opcional)')).toHaveValue('')
  })
})

describe('ManutencoesPage — link da conferência', () => {
  const LINK = '/manutencoes?semCusto=1&veiculo=2&de=2026-11-01&ate=2026-11-30'
  const semCusto = (lista: { params: Record<string, string> }[]) => lista.filter((c) => c.params.semCusto === 'true')

  it('abre no histórico, já filtrado no que falta corrigir, e limpar volta a mostrar tudo', async () => {
    const { user, lista } = montar('Supervisor', LINK)
    await waitFor(() => expect(semCusto(lista)).toHaveLength(1))
    expect(semCusto(lista)[0].params).toMatchObject({ status: 'Realizada', veiculoId: '2', de: '2026-11-01', ate: '2026-11-30' })
    expect(screen.getByLabelText('Custo')).toHaveDisplayValue('Sem custo')

    await user.click(screen.getByRole('button', { name: 'Limpar filtros' }))
    expect(screen.getByLabelText('Custo')).toHaveDisplayValue('Todos')
  })

  it('o motorista não vê custo, então o link não filtra por ele', async () => {
    const { lista } = montar('Motorista', LINK)
    await waitFor(() => expect(lista.length).toBeGreaterThan(0))
    expect(semCusto(lista)).toHaveLength(0)
    expect(screen.queryByLabelText('Custo')).not.toBeInTheDocument()
  })
})
