import { screen, waitFor, within } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { DossieDoVeiculoResponse } from '../api/types'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { fabricarResumoCustos } from '../test/fabricas'
import { renderizar } from '../test/renderizar'
import { DossieDoVeiculoPage } from './DossieDoVeiculoPage'

const DOSSIE: DossieDoVeiculoResponse = {
  nome: 'Strada',
  marca: 'Fiat',
  placa: 'ABC1D23',
  ano: 2022,
  categoria: 'Picape',
  quilometragem: 50_000,
  primeiroRegistro: '2026-10-03T08:00:00',
  ultimoRegistro: '2026-12-20T08:00:00',
  odometro: [
    { ano: 2026, mes: 10, quilometragem: 41_000 },
    { ano: 2026, mes: 12, quilometragem: 50_000 },
  ],
  manutencoes: [
    { tipo: 'Troca de óleo', data: '2026-11-05T00:00:00', quilometragem: 45_000, custo: null, observacao: null },
  ],
  atrasadas: [{ tipo: 'Pneus', quilometragemPrevista: 49_000, dataPrevista: '2026-12-01T00:00:00', prazo: '1.000 km em atraso' }],
  documentos: [
    { tipo: 'Seguro', dataVencimento: '2026-12-01T00:00:00', vencido: true },
    { tipo: 'Outro', descricao: 'Tacógrafo', dataVencimento: '2027-05-01T00:00:00', vencido: false },
  ],
}

function montar(dossie = DOSSIE) {
  const chamadas = capturar('get', '/veiculo/:id/dossie', ({ params }) =>
    responderJson(
      params.interno === 'true'
        ? { ...dossie, manutencoes: dossie.manutencoes.map((m) => ({ ...m, custo: 350, observacao: 'Filtro trocado' })) }
        : dossie,
    )(),
  )
  const resumo = capturar('get', '/custo/resumo', responderJson(fabricarResumoCustos({ total: 1234.5 })))
  const conferencia = capturar(
    'get',
    '/custo/conferencia',
    responderJson([{ tipo: 'RotaAberta', quantidade: 1, texto: '1 rota de outro dia continua aberta.' }]),
  )
  const tela = renderizar(
    <Routes>
      <Route path="/veiculos/:id/dossie" element={<DossieDoVeiculoPage />} />
    </Routes>,
    { papel: 'Operador', rota: '/veiculos/3/dossie' },
  )
  return { ...tela, chamadas, resumo, conferencia }
}

const documento = () => screen.findByRole('article', { name: 'Dossiê do veículo ABC1D23' })
const imprimir = () => screen.getByRole('button', { name: 'Imprimir ou salvar PDF' })

afterEach(() => vi.unstubAllGlobals())

describe('DossieDoVeiculoPage', () => {
  it('abre na versão para terceiros, sem pedir nem mostrar custo', async () => {
    const { chamadas, resumo, conferencia } = montar()
    const folha = within(await documento())

    expect(chamadas[0].params.interno).toBe('false')
    expect([resumo.length, conferencia.length]).toEqual([0, 0])
    expect(folha.getByText('03/10/2026 a 20/12/2026')).toBeInTheDocument()
    expect(folha.getByText('dez/2026')).toBeInTheDocument()
    expect(folha.getByRole('row', { name: 'Pneus 49.000 km ou 01/12/2026 1.000 km em atraso' })).toBeInTheDocument()
    expect(folha.getByRole('row', { name: 'Seguro 01/12/2026 Vencido' })).toBeInTheDocument()
    expect(folha.getByRole('row', { name: 'Tacógrafo 01/05/2027 Em dia' })).toBeInTheDocument()
    expect(folha.getByText(/Não é laudo nem vistoria/)).toBeInTheDocument()
    expect(folha.queryByRole('columnheader', { name: 'Custo' })).not.toBeInTheDocument()
    expect(folha.queryByText('Uso interno')).not.toBeInTheDocument()
  })

  it('a versão interna traz custos, observação e pontos para conferir, e se identifica', async () => {
    const { user, resumo } = montar()
    await documento()
    await user.click(screen.getByRole('button', { name: 'Uso interno' }))

    const folha = within(await documento())
    expect(await folha.findByText('Filtro trocado')).toBeInTheDocument()
    expect(resumo[0].params).toEqual({ veiculoId: '3' })
    expect(folha.getByText('Uso interno')).toBeInTheDocument()
    expect(folha.getByText('1 rota de outro dia continua aberta.')).toBeInTheDocument()
    expect(folha.getByRole('columnheader', { name: 'Custo' })).toBeInTheDocument()
  })

  it('imprime, com a placa e a versão no nome do arquivo, e devolve o título ao sair', async () => {
    const print = vi.fn()
    vi.stubGlobal('print', print)
    const original = document.title
    const { user, unmount } = montar()
    await documento()
    await waitFor(() => expect(imprimir()).toBeEnabled())
    expect(document.title).toBe('Dossiê ABC1D23')
    await user.click(imprimir())
    expect(print).toHaveBeenCalledOnce()

    await user.click(screen.getByRole('button', { name: 'Uso interno' }))
    await waitFor(() => expect(document.title).toBe('Dossiê ABC1D23 (uso interno)'))
    unmount()
    expect(document.title).toBe(original)
  })

  it('veículo sem registros diz isso em cada seção', async () => {
    montar({
      ...DOSSIE, ano: null, categoria: null, primeiroRegistro: null, ultimoRegistro: null, odometro: [], manutencoes: [], atrasadas: [], documentos: [],
    })
    const folha = within(await documento())
    for (const texto of [
      'Sem registros', 'Não informado', 'Nenhuma leitura registrada.', 'Nenhuma manutenção registrada.',
      'Nenhuma manutenção agendada está atrasada.', 'Nenhum documento cadastrado.',
    ])
      expect(folha.getByText(texto)).toBeInTheDocument()
  })

  it('veículo inexistente mostra o erro e não deixa imprimir', async () => {
    capturar('get', '/veiculo/:id/dossie', responderErro(404, ['Veículo 3 não encontrado.']))
    renderizar(
      <Routes>
        <Route path="/veiculos/:id/dossie" element={<DossieDoVeiculoPage />} />
      </Routes>,
      { papel: 'Admin', rota: '/veiculos/3/dossie' },
    )
    expect(await screen.findByText('Veículo 3 não encontrado.')).toBeInTheDocument()
    expect(imprimir()).toBeDisabled()
  })
})
