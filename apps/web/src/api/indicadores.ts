import { http, unwrap } from './http'
import type {
  AlterarMetasRequest,
  ApiResponse,
  CustoPorKmResponse,
  KmSemRotaResponse,
  ManutencaoNoPrazoResponse,
  PrecoDoCombustivelResponse,
  UsoDaFrotaResponse,
} from './types'

async function consultar<T>(caminho: string, ano: number, mes: number): Promise<T> {
  const { data } = await http.get<ApiResponse<T>>(`/indicador/${caminho}`, { params: { ano, mes } })
  return unwrap(data)
}

/** Só gestão; as metas são do Admin. */
export const indicadoresApi = {
  manutencaoNoPrazo: (ano: number, mes: number) => consultar<ManutencaoNoPrazoResponse>('manutencao', ano, mes),
  kmSemRota: (ano: number, mes: number) => consultar<KmSemRotaResponse>('km-sem-rota', ano, mes),
  precoDoCombustivel: (ano: number, mes: number) => consultar<PrecoDoCombustivelResponse>('combustivel', ano, mes),
  usoDaFrota: (ano: number, mes: number) => consultar<UsoDaFrotaResponse>('uso', ano, mes),
  custoPorKm: (ano: number, mes: number) => consultar<CustoPorKmResponse>('custo-por-km', ano, mes),
  async alterarMetas(metas: AlterarMetasRequest): Promise<void> {
    await http.put('/indicador/metas', metas)
  },
}
