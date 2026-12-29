import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { capturar, responderErro, responderJson } from '../test/capturar'
import { COMBUSTIVEL, CUSTO, USO } from '../test/indicadores'
import { chaveDoMes, mesesRecentes, periodoDoIndicador } from '../lib/indicador'
import { renderizar } from '../test/renderizar'
import { CustoPorKmPage } from './CustoPorKmPage'
import { PrecoDoCombustivelPage } from './PrecoDoCombustivelPage'
import { UsoDaFrotaPage } from './UsoDaFrotaPage'

const MES = chaveDoMes(mesesRecentes(1)[0])
const linha = (nome: RegExp) => screen.findByRole('row', { name: nome })

describe('detalhes dos indicadores', () => {
  it('combustível: preço médio com três casas e o pago a mais em cada posto', async () => {
    capturar('get', '/indicador/combustivel', responderJson(COMBUSTIVEL))
    renderizar(<PrecoDoCombustivelPage />, { papel: 'Supervisor' })
    expect(await linha(/Posto Sul/)).toHaveTextContent('Mais barato')
    expect(await linha(/Posto Norte/)).toHaveTextContent(/R\$\s6,600.*R\$\s60,00/)
    expect(await linha(/Posto Leste/)).toHaveTextContent(/R\$\s4,125.*único posto no mês/)
  })

  it('combustível: diz quanto cada posto rende, e só quando há registros para isso', async () => {
    const posto = { tipoCombustivelId: 1, tipoCombustivelNome: 'Diesel S10', abastecimentosMedidos: 24 }
    capturar('get', '/indicador/combustivel', responderJson({
      ...COMBUSTIVEL,
      postos: [],
      rendimento: [
        { ...posto, postoId: 1, postoNome: 'Posto Alfa', diferenca: 6.4, situacao: 'RendeMais' },
        { ...posto, postoId: 2, postoNome: 'Posto Beta', diferenca: -2.1, situacao: 'SemDiferenca' },
        { ...posto, postoId: 3, postoNome: 'Posto Gama', diferenca: -8, situacao: 'RendeMenos' },
        { ...posto, postoId: 4, postoNome: 'Posto Delta', abastecimentosMedidos: 7, diferenca: null, situacao: 'PoucosRegistros' },
      ],
    }))
    renderizar(<PrecoDoCombustivelPage />, { papel: 'Operador' })
    expect(await linha(/Posto Alfa/)).toHaveTextContent('Rende 6,4% mais24')
    expect(await linha(/Posto Beta/)).toHaveTextContent('Sem diferença relevante')
    expect(await linha(/Posto Gama/)).toHaveTextContent('Rende 8% menos')
    expect(await linha(/Posto Delta/)).toHaveTextContent('Poucos registros7')
  })

  it('uso: dias e percentual de cada veículo', async () => {
    capturar('get', '/indicador/uso', responderJson(USO))
    renderizar(<UsoDaFrotaPage />, { papel: 'Operador' })
    expect(await linha(/Strada/)).toHaveTextContent('102050%')
    expect(await linha(/Atego/)).toHaveTextContent('100%')
  })

  it('custo por km: compara com a categoria', async () => {
    capturar('get', '/indicador/custo-por-km', responderJson(CUSTO))
    renderizar(<CustoPorKmPage />, { papel: 'Operador' })
    expect(await linha(/Master/)).toHaveTextContent('33,3% acima da média')
    expect(await linha(/Ducato/)).toHaveTextContent('33,3% abaixo da média')
    expect(await linha(/Fiorino/)).toHaveTextContent('sem outro para comparar')
  })

  it('os pontos para conferir abrem com o link no período que o número cobre', async () => {
    capturar('get', '/indicador/custo-por-km', responderJson(CUSTO))
    const { user } = renderizar(<CustoPorKmPage />, { papel: 'Admin', rota: `/indicadores/custo-por-km?mes=${MES}` })
    await user.click(await screen.findByRole('button', { name: '2 pontos para conferir: Custo por km' }))
    expect(screen.getByText('3 veículos sem categoria ficam fora da comparação.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Ver veículos' })).toHaveAttribute('href', '/veiculos')
    const { de, ate } = periodoDoIndicador({ meses: 3 }, { ano: Number(MES.slice(0, 4)), mes: Number(MES.slice(5)) })
    expect(screen.getByRole('link', { name: 'Ver manutenções sem custo' })).toHaveAttribute('href', `/manutencoes?semCusto=1&de=${de}&ate=${ate}`)
  })

  it('sem pendência diz que não há nada a conferir', async () => {
    capturar('get', '/indicador/uso', responderJson(USO))
    renderizar(<UsoDaFrotaPage />, { papel: 'Operador' })
    expect(await screen.findByText('Nada a conferir')).toBeInTheDocument()
  })

  it('a falha da consulta aparece na tabela', async () => {
    capturar('get', '/indicador/uso', responderErro(422, ['Consulta recusada.']))
    renderizar(<UsoDaFrotaPage />, { papel: 'Admin' })
    expect(await screen.findByText('Consulta recusada.')).toBeInTheDocument()
  })
})
