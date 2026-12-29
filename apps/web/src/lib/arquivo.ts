/** Espelha `LayoutDaPlanilha.TamanhoMaximo` da API, que é quem recusa de verdade. */
export const TAMANHO_MAXIMO_DA_PLANILHA = 2 * 1024 * 1024

export function erroDaPlanilha(arquivo: File): string | null {
  if (!arquivo.name.toLowerCase().endsWith('.xlsx')) {
    return 'Escolha um arquivo .xlsx. No Excel ou no Google Planilhas, salve ou baixe nesse formato.'
  }
  if (arquivo.size > TAMANHO_MAXIMO_DA_PLANILHA) return 'A planilha deve ter até 2 MB.'
  return null
}

export function lerEmBase64(arquivo: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const leitor = new FileReader()
    leitor.onload = () => resolve(String(leitor.result).split(',')[1] ?? '')
    leitor.onerror = () => reject(new Error('Não foi possível ler o arquivo.'))
    leitor.readAsDataURL(arquivo)
  })
}
