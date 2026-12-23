import { useSyncExternalStore } from 'react'
import { gravarPreferencia } from './preferencias'

export type Tema = 'claro' | 'escuro'

/** ⚠️ O script do `index.html` lê esta mesma chave antes da primeira pintura. */
const CHAVE = 'frota360.tema'
const ouvintes = new Set<() => void>()

/** O `<html>` é a fonte de verdade: é ele que o CSS lê e que o script do `<head>` já marcou. */
function temaAtual(): Tema {
  return document.documentElement.dataset.tema === 'escuro' ? 'escuro' : 'claro'
}

export function mudarTema(tema: Tema) {
  if (tema === 'escuro') document.documentElement.dataset.tema = 'escuro'
  else delete document.documentElement.dataset.tema
  gravarPreferencia(CHAVE, tema)
  ouvintes.forEach((avisar) => avisar())
}

function assinar(avisar: () => void) {
  ouvintes.add(avisar)
  return () => ouvintes.delete(avisar)
}

export function useTema(): Tema {
  return useSyncExternalStore(assinar, temaAtual)
}
