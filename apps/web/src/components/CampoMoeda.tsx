import { exibirMoeda, lerMoeda } from '../lib/moeda'

interface CampoMoedaProps {
  id: string
  rotulo: string
  /** Número com ponto decimal ("5.89"), ou vazio. */
  valor: string
  onChange: (valor: string) => void
  /** Obrigatório também exige valor maior que zero. */
  required?: boolean
}

/**
 * Dinheiro, digitado da direita para a esquerda: 5 → 0,05, 58 → 0,58, 589 → 5,89.
 * Só para dinheiro: em quantidade (litros, km), 48,5 viraria 0,485.
 */
export function CampoMoeda({ id, rotulo, valor, onChange, required }: Readonly<CampoMoedaProps>) {
  return (
    <div className="field">
      <label htmlFor={id}>{rotulo}</label>
      <input
        id={id}
        className="input"
        type="text"
        inputMode="numeric"
        autoComplete="off"
        required={required}
        pattern={required ? '.*[1-9].*' : undefined}
        title={required ? 'Informe um valor maior que zero.' : undefined}
        placeholder={exibirMoeda('0')}
        value={exibirMoeda(valor)}
        onChange={(e) => onChange(lerMoeda(e.target.value, valor))}
        onSelect={({ currentTarget: campo }) => {
          // O cursor fica sempre no fim; selecionar tudo continua possível.
          const fim = campo.value.length
          if (campo.selectionStart === campo.selectionEnd && campo.selectionEnd !== fim) campo.setSelectionRange(fim, fim)
        }}
      />
    </div>
  )
}
