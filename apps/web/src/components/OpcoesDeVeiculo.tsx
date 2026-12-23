import type { VeiculoResponse } from '../api/types'

const opcao = (v: VeiculoResponse) => (
  <option key={v.id} value={v.id}>
    {v.placa} — {v.nomeVeiculo}
  </option>
)

/** Para filtros e para a despesa: os inativos ficam ao alcance, num grupo à parte no fim da lista. */
export function OpcoesDeVeiculo({ veiculos }: { veiculos: VeiculoResponse[] }) {
  const inativos = veiculos.filter((v) => !v.ativo)

  return (
    <>
      {veiculos.filter((v) => v.ativo).map(opcao)}
      {inativos.length > 0 && <optgroup label="Inativos">{inativos.map(opcao)}</optgroup>}
    </>
  )
}
