import type { DocumentoResponse, SituacaoDoDocumento, TipoDocumento } from '../api/types'

/** Espelha `RegrasDeDocumento.FaixaAvisoDias` da API: mexeu numa, mexa na outra. */
export const FAIXA_AVISO_DOCUMENTO = 30

export const ROTULO_DO_TIPO: Record<TipoDocumento, string> = {
  Licenciamento: 'Licenciamento',
  Seguro: 'Seguro',
  Cnh: 'CNH',
  Outro: 'Outro',
}

export const SITUACAO_DO_DOCUMENTO: Record<SituacaoDoDocumento, { rotulo: string; classe: string }> = {
  Vencido: { rotulo: 'Vencido', classe: 'tag tag-danger' },
  Vencendo: { rotulo: 'Vencendo', classe: 'tag tag-warning' },
  EmDia: { rotulo: 'Em dia', classe: 'tag tag-success' },
  SemAviso: { rotulo: 'Sem aviso', classe: 'tag tag-neutral' },
}

export function nomeDoDocumento(d: Pick<DocumentoResponse, 'tipo' | 'descricao'>): string {
  return d.tipo === 'Outro' && d.descricao ? d.descricao : ROTULO_DO_TIPO[d.tipo]
}

export function donoDoDocumento(d: DocumentoResponse): string {
  return d.motoristaNome ?? `${d.veiculoPlaca} — ${d.veiculoNome}`
}

export function prazoDoDocumento(dias: number): string {
  if (dias === 0) return 'vence hoje'
  if (dias === 1) return 'vence amanhã'
  if (dias > 1) return `vence em ${dias} dias`
  return dias === -1 ? 'venceu ontem' : `venceu há ${-dias} dias`
}
