import type { VeiculoResponse } from '../api/types'

/** O que um formulário oferece: os ativos e, na edição, o veículo que o registro já tem. */
export function veiculosParaLancar(veiculos: VeiculoResponse[], atualId?: number): VeiculoResponse[] {
  return veiculos.filter((v) => v.ativo || v.id === atualId)
}
