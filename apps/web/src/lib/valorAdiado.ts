import { useEffect, useState } from 'react'

/** O valor depois de `ms` parado, para a digitação não virar uma requisição por tecla. */
export function useValorAdiado<T>(valor: T, ms = 400): T {
  const [adiado, setAdiado] = useState(valor)

  useEffect(() => {
    const espera = setTimeout(() => setAdiado(valor), ms)
    return () => clearTimeout(espera)
  }, [valor, ms])

  return adiado
}
