import { useState } from 'react'
import { Link } from 'react-router-dom'
import type { PontoAConferir } from '../api/types'
import { destinoDaConferencia, type RecorteDaConferencia } from '../lib/conferencia'
import { PainelDialog } from './Table'

/** O que falta no número ao lado (RN38). O texto vem da API; aqui só o link de cada ponto. */
export function PontosAConferir({
  pontos,
  numero,
  recorte,
}: {
  pontos: PontoAConferir[]
  /** O número conferido, para o título do diálogo. */
  numero: string
  recorte: RecorteDaConferencia
}) {
  const [aberto, setAberto] = useState(false)

  if (pontos.length === 0) return <span style={{ color: 'var(--color-text-muted)' }}>Nada a conferir</span>

  const contagem = pontos.length === 1 ? '1 ponto para conferir' : `${pontos.length} pontos para conferir`
  return (
    <>
      <button type="button" className="btn-texto" aria-label={`${contagem}: ${numero}`} onClick={() => setAberto(true)}>
        {contagem}
      </button>
      {aberto && (
        <PainelDialog
          titulo="Pontos para conferir"
          descricao={`O que pode deixar "${numero}" incompleto. Gasto ou rota que ninguém lançou não aparece aqui.`}
          largura={620}
          onFechar={() => setAberto(false)}
        >
          <ul className="m-0 flex list-none flex-col gap-3 p-0">
            {pontos.map((ponto) => {
              const destino = destinoDaConferencia(ponto.tipo, recorte)
              return (
                <li key={ponto.tipo} className="card p-4">
                  <div>{ponto.texto}</div>
                  {destino && (
                    <Link to={destino.para} className="mt-1 inline-block">
                      {destino.rotulo}
                    </Link>
                  )}
                </li>
              )
            })}
          </ul>
        </PainelDialog>
      )}
    </>
  )
}
