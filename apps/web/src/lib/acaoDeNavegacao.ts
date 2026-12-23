import { useEffect, useEffectEvent } from 'react'
import { useLocation, useNavigate } from 'react-router-dom'
import type { ManutencaoResponse } from '../api/types'

/** O que a tela de destino deve abrir ao chegar. Viaja no `state` do link, nunca na URL. */
export type AcaoDeNavegacao =
  | { tipo: 'lancar' }
  | { tipo: 'concluir' | 'replanejar'; manutencao: ManutencaoResponse }

/** O `state` é limpo assim que lido: sem isso, recarregar a página reabriria o diálogo. */
export function useAcaoDeNavegacao(executar: (acao: AcaoDeNavegacao) => void) {
  const { state, pathname } = useLocation()
  const navigate = useNavigate()
  const acao = (state as { acao?: AcaoDeNavegacao } | null)?.acao

  const consumir = useEffectEvent((recebida: AcaoDeNavegacao) => {
    navigate(pathname, { replace: true, state: null })
    executar(recebida)
  })

  useEffect(() => {
    if (acao) consumir(acao)
  }, [acao])
}
