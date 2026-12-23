import { useIsFetching, useQueryClient, type Query } from '@tanstack/react-query'

/** Tudo o que a tela aberta está mostrando, menos o cálculo de trajeto: cada chamada dele é cobrada. */
const DA_TELA = {
  type: 'active' as const,
  predicate: (query: Query) => query.queryKey[0] !== 'rota',
}

export function BotaoAtualizar() {
  const queryClient = useQueryClient()
  const atualizando = useIsFetching(DA_TELA) > 0

  return (
    <button
      type="button"
      className="btn btn-secondary"
      onClick={() => queryClient.refetchQueries(DA_TELA)}
      disabled={atualizando}
    >
      {atualizando ? 'Atualizando…' : 'Atualizar'}
    </button>
  )
}
