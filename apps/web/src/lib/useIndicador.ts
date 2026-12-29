import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { useSearchParams } from 'react-router-dom'
import type { IndicadorResponse } from '../api/types'
import { chaveDoMes, mesesRecentes, type DefinicaoDoIndicador, type Mes } from './indicador'

/** O mês vive na URL para acompanhar a ida ao detalhe e a volta. */
export function useMesDoIndicador() {
  const [meses] = useState(() => mesesRecentes(13))
  const [params, setParams] = useSearchParams()
  const mes = meses.find((m) => chaveDoMes(m) === params.get('mes')) ?? meses[0]
  return { meses, mes, mudarMes: (chave: string) => setParams({ mes: chave }, { replace: true }) }
}

export function useIndicador<T extends IndicadorResponse>({ chave, buscar }: DefinicaoDoIndicador<T>, { ano, mes }: Mes) {
  return useQuery({
    queryKey: ['indicadores', chave, ano, mes],
    queryFn: () => buscar(ano, mes),
    // Quase toda tela muda estes números: refazer ao abrir dispensa invalidar em cada uma.
    staleTime: 0,
  })
}
