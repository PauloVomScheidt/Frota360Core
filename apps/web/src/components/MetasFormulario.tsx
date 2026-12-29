import { useState, type FormEvent } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { mensagensDeErro } from '../api/errors'
import { indicadoresApi } from '../api/indicadores'
import type { AlterarMetasRequest } from '../api/types'
import { FormDialog, SecaoCampos } from './Table'

const CAMPOS: { campo: keyof AlterarMetasRequest; rotulo: string }[] = [
  { campo: 'manutencaoNoPrazo', rotulo: 'Manutenção no prazo, mínimo (%)' },
  { campo: 'kmSemRota', rotulo: 'Km sem rota, máximo (%)' },
  { campo: 'precoDoCombustivel', rotulo: 'Preço do combustível, máximo (%)' },
  { campo: 'usoDaFrota', rotulo: 'Uso da frota, mínimo (%)' },
  { campo: 'custoPorKm', rotulo: 'Custo por km acima da média, máximo (%)' },
]

export function MetasFormulario({ metas, onFechar }: { metas: AlterarMetasRequest; onFechar: () => void }) {
  const queryClient = useQueryClient()
  const [form, setForm] = useState(
    () => Object.fromEntries(CAMPOS.map(({ campo }) => [campo, String(metas[campo])])) as Record<keyof AlterarMetasRequest, string>,
  )
  const mutation = useMutation({
    mutationFn: () =>
      indicadoresApi.alterarMetas({
        manutencaoNoPrazo: Number(form.manutencaoNoPrazo),
        kmSemRota: Number(form.kmSemRota),
        precoDoCombustivel: Number(form.precoDoCombustivel),
        usoDaFrota: Number(form.usoDaFrota),
        custoPorKm: Number(form.custoPorKm),
      }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['indicadores'] })
      onFechar()
    },
  })

  function salvar(e: FormEvent) {
    e.preventDefault()
    mutation.mutate()
  }

  return (
    <FormDialog
      titulo="Metas dos indicadores"
      descricao="Valem para toda a empresa e aparecem para a gestão."
      textoConfirmar="Salvar"
      textoPendente="Salvando…"
      pending={mutation.isPending}
      erros={mutation.error ? mensagensDeErro(mutation.error, 'Não foi possível alterar as metas.') : []}
      onSubmit={salvar}
      onCancelar={onFechar}
    >
      <SecaoCampos>
        {CAMPOS.map(({ campo, rotulo }, i) => (
          <div className="field" key={campo}>
            <label htmlFor={campo}>{rotulo}</label>
            <input
              id={campo}
              type="number"
              className="input"
              min={1}
              max={100}
              required
              autoFocus={i === 0}
              value={form[campo]}
              onChange={(e) => setForm({ ...form, [campo]: e.target.value })}
            />
          </div>
        ))}
      </SecaoCampos>
    </FormDialog>
  )
}
