import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { ImportacaoConferidaResponse, Role } from '../api/types'
import { TAMANHO_MAXIMO_DA_PLANILHA } from '../lib/arquivo'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { renderizar } from '../test/renderizar'
import { ImportarPage } from './ImportarPage'

const COM_ERRO: ImportacaoConferidaResponse = {
  podeImportar: false,
  abas: [
    { nome: 'Veículos', novas: 1, ignoradas: 0, comErro: 0, linhas: [{ numero: 2, identificacao: 'XYZ9K87 Strada', situacao: 'Nova', mensagens: [] }] },
    {
      nome: 'Manutenções feitas',
      novas: 1,
      ignoradas: 0,
      comErro: 1,
      linhas: [
        { numero: 2, identificacao: 'XYZ9K87 Revisão', situacao: 'Nova', mensagens: [] },
        { numero: 3, identificacao: 'ZZZ9Z99 Revisão', situacao: 'Erro', mensagens: ['O veículo ZZZ9Z99 não está cadastrado.'] },
      ],
    },
  ],
}
const PRONTA: ImportacaoConferidaResponse = { podeImportar: true, abas: [COM_ERRO.abas[0]] }
const CONCLUIDA = { veiculos: 1, manutencoes: 2, convitesEnviados: 0, convitesNaoEnviados: [] }

const planilha = (nome = 'frota.xlsx', conteudo = 'PK') => new File([conteudo], nome)
const enviar = (arquivo: File) =>
  fireEvent.change(screen.getByLabelText('Planilha para importar'), { target: { files: [arquivo] } })

function montar(conferida = PRONTA, papel: Role = 'Admin') {
  const conferir = capturar('post', '/importacao/conferir', responderJson(conferida))
  const importar = capturar('post', '/importacao', responderJson(CONCLUIDA))
  return { ...renderizar(<ImportarPage />, { rota: '/importar', papel }), conferir, importar }
}

describe('ImportarPage', () => {
  it('confere o arquivo em base64, e só grava depois do Importar', async () => {
    const { user, conferir, importar } = montar()
    enviar(planilha())

    expect(await screen.findByText('1 linha pronta para importar.')).toBeInTheDocument()
    expect(conferir[0].corpo).toEqual({ arquivo: btoa('PK') })
    expect(importar).toHaveLength(0)

    await user.click(screen.getByRole('button', { name: 'Importar' }))
    expect(await screen.findByText(/1 veículo, 2 manutenções/)).toBeInTheDocument()
    expect(importar[0].corpo).toEqual({ arquivo: btoa('PK') })
    expect(screen.queryByRole('button', { name: 'Importar' })).not.toBeInTheDocument()
  })

  it('com erro abre na aba do erro, com ele no topo, e não oferece importar', async () => {
    montar(COM_ERRO)
    enviar(planilha())

    expect(await screen.findByText('1 linha para corrigir.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /Manutenções feitas/ })).toHaveAttribute('aria-pressed', 'true')
    const primeira = screen.getAllByRole('row')[1]
    expect(within(primeira).getByText('Corrigir')).toBeInTheDocument()
    expect(within(primeira).getByText('O veículo ZZZ9Z99 não está cadastrado.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Importar' })).not.toBeInTheDocument()
  })

  it('texto vindo da planilha aparece como texto, nunca como HTML', async () => {
    const html = '<img src=x onerror=alert(1)>'
    montar({ podeImportar: true, abas: [{ ...PRONTA.abas[0], linhas: [{ numero: 2, identificacao: html, situacao: 'Nova', mensagens: [] }] }] })
    enviar(planilha())
    expect(await screen.findByText(html)).toBeInTheDocument()
    expect(document.querySelector('img[src="x"]')).toBeNull()
  })

  it.each([
    ['frota.xls', planilha('frota.xls'), /Escolha um arquivo \.xlsx/],
    ['acima de 2 MB', planilha('grande.xlsx', 'x'.repeat(TAMANHO_MAXIMO_DA_PLANILHA + 1)), /até 2 MB/],
  ])('%s nem chega à API', async (_, arquivo, mensagem) => {
    const { conferir } = montar()
    enviar(arquivo)
    expect(await screen.findByText(mensagem)).toBeInTheDocument()
    expect(conferir).toHaveLength(0)
  })

  it('mostra a recusa da API, e a planilha corrigida limpa o erro', async () => {
    montar()
    capturar('post', '/importacao/conferir', responderErro(422, [], 'Não foi possível ler o arquivo.'))
    enviar(planilha())
    expect(await screen.findByText('Não foi possível ler o arquivo.')).toBeInTheDocument()

    capturar('post', '/importacao/conferir', responderJson(PRONTA))
    enviar(planilha())
    expect(await screen.findByText('1 linha pronta para importar.')).toBeInTheDocument()
    expect(screen.queryByText('Não foi possível ler o arquivo.')).not.toBeInTheDocument()
  })

  it('diz quais convites não saíram e por quê', async () => {
    const { user } = montar()
    capturar('post', '/importacao', responderJson({
      ...CONCLUIDA, convitesEnviados: 1, convitesNaoEnviados: [{ linha: 4, email: 'ana@x.com', motivo: 'Falhou.' }],
    }))
    enviar(planilha())
    await user.click(await screen.findByRole('button', { name: 'Importar' }))
    expect(await screen.findByText('Linha 4, ana@x.com: Falhou.')).toBeInTheDocument()
    expect(screen.getByText(/1 convite enviado/)).toBeInTheDocument()
  })

  it('só o Supervisor é avisado de que a aba Motoristas não é dele', async () => {
    const { unmount } = montar()
    expect(screen.queryByText(/só é importada pelo Admin/)).not.toBeInTheDocument()
    unmount()
    montar(PRONTA, 'Supervisor')
    await waitFor(() => expect(screen.getByText(/só é importada pelo Admin/)).toBeInTheDocument())
  })
})
