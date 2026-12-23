import { useEffect } from 'react'
import { AdvancedMarker, Map, Pin, useMap, useMapsLibrary } from '@vis.gl/react-google-maps'
import { CENTRO_PADRAO } from '../lib/googleMaps'
import { useTema, type Tema } from '../lib/tema'

interface Ponto {
  lat: number
  lng: number
}

/** O Maps não aceita `var()`: as cores precisam chegar resolvidas, e de novo a cada troca de tema. */
function corDoToken(token: string): string {
  return getComputedStyle(document.documentElement).getPropertyValue(token).trim()
}

/**
 * Mapa do trajeto: marcador de partida, de chegada e a linha entre eles.
 *
 * A polyline é desenhada de forma imperativa porque o `@vis.gl/react-google-maps` não
 * traz um componente para ela — só para marcadores e para o mapa.
 */
export function MapaRota({
  partida,
  chegada,
  polyline,
}: {
  partida: Ponto | null
  chegada: Ponto | null
  polyline: string | null
}) {
  const tema = useTema()
  const partidaCor = corDoToken('--color-accent')
  const chegadaCor = corDoToken('--color-danger')
  const miolo = corDoToken('--color-bg')

  return (
    <Map
      // O Maps só lê o esquema de cores na criação do mapa.
      key={tema}
      colorScheme={tema === 'escuro' ? 'DARK' : 'LIGHT'}
      className="mapa-rota"
      defaultCenter={CENTRO_PADRAO}
      defaultZoom={3}
      gestureHandling="cooperative"
      disableDefaultUI
      zoomControl
      mapId="frota360-rota"
    >
      {partida && (
        <AdvancedMarker position={partida} title="Partida">
          <Pin background={partidaCor} borderColor={partidaCor} glyphColor={miolo} />
        </AdvancedMarker>
      )}
      {chegada && (
        <AdvancedMarker position={chegada} title="Chegada">
          <Pin background={chegadaCor} borderColor={chegadaCor} glyphColor={miolo} />
        </AdvancedMarker>
      )}
      <Tracado partida={partida} chegada={chegada} polyline={polyline} tema={tema} />
    </Map>
  )
}

function Tracado({
  partida,
  chegada,
  polyline,
  tema,
}: {
  partida: Ponto | null
  chegada: Ponto | null
  polyline: string | null
  tema: Tema
}) {
  const map = useMap()
  const geometry = useMapsLibrary('geometry')

  useEffect(() => {
    if (!map) return

    // `decodePath` vem da biblioteca `geometry` do próprio Maps — decodificar a polyline
    // não precisa de dependência extra.
    const caminho =
      polyline && geometry ? geometry.encoding.decodePath(polyline) : null

    const linha = caminho
      ? new google.maps.Polyline({
          path: caminho,
          map,
          strokeColor: corDoToken('--color-accent'),
          strokeOpacity: 0.9,
          strokeWeight: 4,
        })
      : null

    // Enquadra o que existir: o traçado inteiro quando há, ou os dois pontos soltos
    // enquanto o cálculo não voltou.
    const limites = new google.maps.LatLngBounds()
    if (caminho) caminho.forEach((p) => limites.extend(p))
    else {
      if (partida) limites.extend(partida)
      if (chegada) limites.extend(chegada)
    }

    if (!limites.isEmpty()) {
      map.fitBounds(limites, 32)
      // Um ponto só não tem área: o fitBounds levaria ao zoom máximo.
      if (!caminho && !(partida && chegada)) map.setZoom(13)
    }

    return () => linha?.setMap(null)
  }, [map, geometry, polyline, partida, chegada, tema])

  return null
}
