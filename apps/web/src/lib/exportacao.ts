import { useMutation } from '@tanstack/react-query'
import { mensagensDeErro } from '../api/errors'

export function useExportacao(exportar: () => Promise<void>) {
  const mutation = useMutation({ mutationFn: exportar })

  return {
    exportar: () => mutation.mutate(),
    pendente: mutation.isPending,
    erros: mutation.error ? mensagensDeErro(mutation.error, 'Não foi possível gerar a planilha.') : [],
  }
}
