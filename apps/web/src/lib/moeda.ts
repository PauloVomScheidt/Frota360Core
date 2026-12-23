import { somenteDigitos } from './format'

const CASAS = 2
const MAXIMO_DE_DIGITOS = 9

/** "5.9" → "5,90". O estado do formulário guarda o número com ponto; só a exibição é brasileira. */
export function exibirMoeda(valor: string): string {
  if (valor === '') return ''
  // Preço já gravado com três casas aparece inteiro: corrigir outro dado não pode arredondá-lo.
  const casas = Math.max(CASAS, valor.split('.')[1]?.length ?? 0)
  return Number(valor).toLocaleString('pt-BR', { minimumFractionDigits: casas, maximumFractionDigits: casas })
}

/** Os dígitos entram pela direita, como no valor do Pix: "589" → "5.89". */
export function lerMoeda(texto: string, valorAnterior: string): string {
  const digitos = somenteDigitos(texto).replace(/^0+/, '').slice(0, MAXIMO_DE_DIGITOS)
  const apagando = texto.length < exibirMoeda(valorAnterior).length
  if (digitos === '' && (apagando || somenteDigitos(texto) === '')) return ''
  return (Number(digitos) / 10 ** CASAS).toFixed(CASAS)
}
