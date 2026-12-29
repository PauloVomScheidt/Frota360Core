import { http, unwrap } from './http'
import { baixarArquivo } from './planilha'
import type { ApiResponse, ImportacaoConcluidaResponse, ImportacaoConferidaResponse } from './types'

/** `arquivo` é o .xlsx em base64; a API o lê, confere e descarta, sem guardar. */
export const importacaoApi = {
  baixarModelo: () => baixarArquivo('/importacao/modelo', {}, 'modelo-de-importacao.xlsx'),
  async conferir(arquivo: string): Promise<ImportacaoConferidaResponse> {
    const { data } = await http.post<ApiResponse<ImportacaoConferidaResponse>>('/importacao/conferir', { arquivo })
    return unwrap(data)
  },
  /** A API refaz a conferência a partir do arquivo: o resultado que a tela mostrou não vai no corpo. */
  async importar(arquivo: string): Promise<ImportacaoConcluidaResponse> {
    const { data } = await http.post<ApiResponse<ImportacaoConcluidaResponse>>('/importacao', { arquivo })
    return unwrap(data)
  },
}
