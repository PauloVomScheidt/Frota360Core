import { http, unwrap } from './http'
import type { ApiResponse, AtualizarDocumentoRequest, DocumentoRequest, DocumentoResponse, ResumoDocumentos } from './types'

/** Só gestão. A lista vem inteira, do que vence antes para o que vence depois. */
export const documentosApi = {
  async getAll(): Promise<DocumentoResponse[]> {
    const { data } = await http.get<ApiResponse<DocumentoResponse[]>>('/documento')
    return unwrap(data)
  },

  async resumo(): Promise<ResumoDocumentos> {
    const { data } = await http.get<ApiResponse<ResumoDocumentos>>('/documento/resumo')
    return unwrap(data)
  },

  async create(body: DocumentoRequest): Promise<DocumentoResponse> {
    const { data } = await http.post<ApiResponse<DocumentoResponse>>('/documento', body)
    return unwrap(data)
  },

  async update(id: number, body: AtualizarDocumentoRequest): Promise<DocumentoResponse> {
    const { data } = await http.put<ApiResponse<DocumentoResponse>>(`/documento/${id}`, body)
    return unwrap(data)
  },

  async remove(id: number): Promise<void> {
    await http.delete(`/documento/${id}`)
  },
}
