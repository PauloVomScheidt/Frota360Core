import { AxiosError } from 'axios'
import { paraInputDate } from '../lib/format'
import { http } from './http'

/** Com `responseType: 'blob'` até o envelope de erro chega como Blob, e `mensagensDeErro` não o leria. */
async function comEnvelopeLegivel(erro: unknown): Promise<unknown> {
  if (erro instanceof AxiosError && erro.response?.data instanceof Blob) {
    try {
      erro.response.data = JSON.parse(await erro.response.data.text())
    } catch {
      // Resposta que não é JSON (proxy fora do ar) cai na mensagem genérica.
    }
  }
  return erro
}

export async function baixarArquivo(caminho: string, params: object, nome: string): Promise<void> {
  try {
    const { data } = await http.get<Blob>(caminho, { params, responseType: 'blob' })
    const url = URL.createObjectURL(data)
    const link = document.createElement('a')
    link.href = url
    link.download = nome
    link.click()
    // O Safari cancela o download se a URL for revogada no mesmo ciclo.
    setTimeout(() => URL.revokeObjectURL(url), 1000)
  } catch (erro) {
    throw await comEnvelopeLegivel(erro)
  }
}

/** Baixa o .xlsx de `GET {recurso}/exportar` com os filtros da tela; a API ignora a paginação. */
export const baixarPlanilha = (recurso: string, params: object, assunto: string): Promise<void> =>
  baixarArquivo(`${recurso}/exportar`, params, `${assunto}-${paraInputDate(new Date().toISOString())}.xlsx`)
