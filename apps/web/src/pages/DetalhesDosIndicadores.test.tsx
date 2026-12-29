import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { COMBUSTIVEL, CUSTO, USO } from '../test/indicadores'
import { renderizar } from '../test/renderizar'
import { CustoPorKmPage } from './CustoPorKmPage'
import { PrecoDoCombustivelPage } from './PrecoDoCombustivelPage'
import { UsoDaFrotaPage } from './UsoDaFrotaPage'

const linha = (nome: RegExp) => screen.findByRole('row', { name: nome })

describe('detalhes dos indicadores', () => {
  it('combustível: preço médio com três casas e o pago a mais em cada posto', async () => {
    capturar('get', '/indicador/combustivel', responderJson(COMBUSTIVEL))
    renderizar(<PrecoDoCombustivelPage />, { papel: 'Supervisor' })
    expect(await linha(/Posto Sul/)).toHaveTextContent('Mais barato')
    expect(await linha(/Posto Norte/)).toHaveTextContent(/R\$\s6,600.*R\$\s60,00/)
    expect(await linha(/Posto Leste/)).toHaveTextContent(/R\$\s4,125.*único posto no mês/)
  })

  it('uso: dias e percentual de cada veículo', async () => {
    capturar('get', '/indicador/uso', responderJson(USO))
    renderizar(<UsoDaFrotaPage />, { papel: 'Operador' })
    expect(await linha(/Strada/)).toHaveTextContent('102050%')
    expect(await linha(/Atego/)).toHaveTextContent('100%')
  })

  it('custo por km: compara com a categoria e avisa quantos ficaram fora', async () => {
    capturar('get', '/indicador/custo-por-km', responderJson(CUSTO))
    renderizar(<CustoPorKmPage />, { papel: 'Operador' })
    expect(await linha(/Master/)).toHaveTextContent('33,3% acima da média')
    expect(await linha(/Ducato/)).toHaveTextContent('33,3% abaixo da média')
    expect(await linha(/Fiorino/)).toHaveTextContent('sem outro para comparar')
    expect(screen.getByText('3 veículos sem categoria ficaram fora da comparação')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Ver veículos' })).toHaveAttribute('href', '/veiculos')
  })

  it('custo por km: sem veículo de fora, sem aviso', async () => {
    capturar('get', '/indicador/custo-por-km', responderJson({ ...CUSTO, semCategoria: 0 }))
    renderizar(<CustoPorKmPage />, { papel: 'Admin' })
    await linha(/Master/)
    expect(screen.queryByRole('link', { name: 'Ver veículos' })).not.toBeInTheDocument()
  })

  it('a falha da consulta aparece na tabela', async () => {
    capturar('get', '/indicador/uso', responderErro(422, ['Consulta recusada.']))
    renderizar(<UsoDaFrotaPage />, { papel: 'Admin' })
    expect(await screen.findByText('Consulta recusada.')).toBeInTheDocument()
  })
})
