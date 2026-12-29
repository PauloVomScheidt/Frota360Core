import { http, unwrap } from './http'
import { baixarPlanilha } from './planilha'
import type {
  AgendarLoteRequest,
  ApiResponse,
  ConcluirManutencaoRequest,
  ExportarManutencoesFiltro,
  LoteDeManutencoes,
  ManutencaoFiltro,
  ManutencaoRequest,
  ManutencaoResponse,
  PreviaDoLote,
  RegistrarLoteRealizadoRequest,
  ResultadoPaginado,
  ResumoManutencoes,
  UltimaManutencao,
} from './types'

export const manutencoesApi = {
  /**
   * O servidor ordena por status e km previsto, que não é urgência: para a fila das
   * pendentes, use `useFilaDeManutencao` (`lib/filaDeManutencao.ts`).
   */
  async getAll(filtro: ManutencaoFiltro = {}): Promise<ResultadoPaginado<ManutencaoResponse>> {
    const { data } = await http.get<ApiResponse<ResultadoPaginado<ManutencaoResponse>>>('/manutencao', {
      params: {
        veiculoId: filtro.veiculoId,
        status: filtro.status,
        de: filtro.de,
        ate: filtro.ate,
        semCusto: filtro.semCusto,
        pagina: filtro.pagina,
        tamanhoPagina: filtro.tamanhoPagina,
      },
    })
    return unwrap(data)
  },
  /** Só gestão (403 para o motorista). Alimenta o dashboard, o contador do menu e a fila de manutenção. */
  async resumo(): Promise<ResumoManutencoes> {
    const { data } = await http.get<ApiResponse<ResumoManutencoes>>('/manutencao/resumo')
    return unwrap(data)
  },
  /** Só gestão. Base da sugestão do agendamento. */
  async ultima(veiculoId: number, tipoManutencaoId: number): Promise<UltimaManutencao | null> {
    const { data } = await http.get<ApiResponse<UltimaManutencao | null>>('/manutencao/ultima', {
      params: { veiculoId, tipoManutencaoId },
    })
    return unwrap(data)
  },
  async previaDoLote(tipoManutencaoId: number): Promise<PreviaDoLote[]> {
    const { data } = await http.get<ApiResponse<PreviaDoLote[]>>('/manutencao/lote/previa', { params: { tipoManutencaoId } })
    return unwrap(data)
  },
  /** Tudo ou nada: um veículo recusado devolve 422 com a placa, e nenhuma é gravada. */
  async agendarLote(body: AgendarLoteRequest): Promise<LoteDeManutencoes> {
    const { data } = await http.post<ApiResponse<LoteDeManutencoes>>('/manutencao/lote', body)
    return unwrap(data)
  },
  /** Tudo ou nada, como `agendarLote`. Avança odômetros e gera custo: invalidar veículos e custos. */
  async registrarLoteRealizado(body: RegistrarLoteRealizadoRequest): Promise<LoteDeManutencoes> {
    const { data } = await http.post<ApiResponse<LoteDeManutencoes>>('/manutencao/lote/realizadas', body)
    return unwrap(data)
  },
  async getById(id: number): Promise<ManutencaoResponse> {
    const { data } = await http.get<ApiResponse<ManutencaoResponse>>(`/manutencao/${id}`)
    return unwrap(data)
  },
  async create(body: ManutencaoRequest): Promise<ManutencaoResponse> {
    const { data } = await http.post<ApiResponse<ManutencaoResponse>>('/manutencao', body)
    return unwrap(data)
  },
  /** Só registro pendente aceita edição; realizada/cancelada → 422. */
  async update(id: number, body: ManutencaoRequest): Promise<ManutencaoResponse> {
    const { data } = await http.put<ApiResponse<ManutencaoResponse>>(`/manutencao/${id}`, body)
    return unwrap(data)
  },
  /**
   * Efeito colateral: quando `quilometragemRealizada` > quilometragem atual, o
   * veículo é atualizado (nunca retrocede). Invalidar também o cache de veículos.
   */
  async concluir(id: number, body: ConcluirManutencaoRequest): Promise<ManutencaoResponse> {
    const { data } = await http.post<ApiResponse<ManutencaoResponse>>(`/manutencao/${id}/concluir`, body)
    return unwrap(data)
  },
  /** Só registro concluído; o odômetro avança como em `concluir`. A observação enviada substitui a atual, mesmo vazia. */
  async corrigirConclusao(id: number, body: ConcluirManutencaoRequest): Promise<ManutencaoResponse> {
    const { data } = await http.put<ApiResponse<ManutencaoResponse>>(`/manutencao/${id}/conclusao`, body)
    return unwrap(data)
  },
  async remove(id: number): Promise<void> {
    await http.delete(`/manutencao/${id}`)
  },

  /** Só gestão. Recorte acima de 10.000 linhas volta 422. */
  exportar(filtro: ExportarManutencoesFiltro): Promise<void> {
    return baixarPlanilha('/manutencao', filtro, 'manutencoes')
  },
}
