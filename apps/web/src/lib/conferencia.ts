import { useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import type { TipoDePontoAConferir } from '../api/types'
import { filtroDePeriodo, type FiltroDePeriodo } from './periodo'

/** O recorte do número conferido, para o link abrir a tela já filtrada nele. */
export interface RecorteDaConferencia {
  veiculoId?: number
  de?: string
  ate?: string
}

function comRecorte(caminho: string, { veiculoId, de, ate }: RecorteDaConferencia, marcas: Record<string, string> = {}) {
  const params = new URLSearchParams(marcas)
  if (veiculoId) params.set('veiculo', String(veiculoId))
  if (de) params.set('de', de)
  if (ate) params.set('ate', ate)
  const busca = params.toString()
  return busca ? `${caminho}?${busca}` : caminho
}

export interface DestinoDaConferencia {
  para: string
  rotulo: string
}

/** Onde se corrige cada ponto. Nulo quando é só uma informação: não há o que corrigir. */
export function destinoDaConferencia(tipo: TipoDePontoAConferir, recorte: RecorteDaConferencia): DestinoDaConferencia | null {
  switch (tipo) {
    case 'ManutencaoSemCusto':
      return { para: comRecorte('/manutencoes', recorte, { semCusto: '1' }), rotulo: 'Ver manutenções sem custo' }
    case 'AbastecimentoNaoConferido':
      return { para: comRecorte('/abastecimentos', recorte, { aConferir: '1' }), rotulo: 'Ver abastecimentos para conferir' }
    case 'VeiculoSemAbastecimento':
    case 'PoucosAbastecimentos':
      return { para: comRecorte('/abastecimentos', recorte), rotulo: 'Ver abastecimentos' }
    case 'RotaAberta':
      return { para: '/rotas?aba=abertas', rotulo: 'Ver rotas abertas' }
    case 'KmSemRota':
      return { para: '/rotas?aba=semRota', rotulo: 'Ver km sem rota' }
    case 'VeiculoSemCategoria':
      return { para: '/veiculos', rotulo: 'Ver veículos' }
    case 'ManutencaoSemPrevisao':
    case 'CombustivelEmUmPosto':
      return null
  }
}

const data = (valor: string | null) => (valor && /^\d{4}-\d{2}-\d{2}$/.test(valor) ? valor : '')

/**
 * O filtro inicial pedido pelo link. Lido uma vez: dali em diante quem manda é a tela.
 * O `periodoInicial` só vale para quem chega sem link: um link sem datas pede o período todo.
 */
export function useRecorteDaUrl(periodoInicial = filtroDePeriodo('todos')) {
  const [params] = useSearchParams()
  const [recorte] = useState(() => {
    const [de, ate] = [data(params.get('de')), data(params.get('ate'))]
    const semDatas = params.size > 0 ? filtroDePeriodo('todos') : periodoInicial
    const periodo: FiltroDePeriodo = de || ate ? { periodo: 'personalizado', de, ate } : semDatas
    return {
      veiculo: /^\d+$/.test(params.get('veiculo') ?? '') ? params.get('veiculo')! : '',
      periodo,
      semCusto: params.has('semCusto'),
      aConferir: params.has('aConferir'),
    }
  })
  return recorte
}
