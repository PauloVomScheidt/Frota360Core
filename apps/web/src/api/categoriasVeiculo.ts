import { http, unwrap } from './http'
import type {
  ApiResponse,
  CategoriaVeiculoRequest,
  CategoriaVeiculoResponse,
  CategoriaVeiculoUpdateRequest,
} from './types'

export const categoriasVeiculoApi = {
  async getAll(apenasAtivos = false): Promise<CategoriaVeiculoResponse[]> {
    const { data } = await http.get<ApiResponse<CategoriaVeiculoResponse[]>>('/categoriaveiculo', {
      params: { apenasAtivos },
    })
    return unwrap(data)
  },

  async create(body: CategoriaVeiculoRequest): Promise<CategoriaVeiculoResponse> {
    const { data } = await http.post<ApiResponse<CategoriaVeiculoResponse>>('/categoriaveiculo', body)
    return unwrap(data)
  },

  async update(id: number, body: CategoriaVeiculoUpdateRequest): Promise<CategoriaVeiculoResponse> {
    const { data } = await http.put<ApiResponse<CategoriaVeiculoResponse>>(`/categoriaveiculo/${id}`, body)
    return unwrap(data)
  },

  async remove(id: number): Promise<void> {
    await http.delete(`/categoriaveiculo/${id}`)
  },
}
