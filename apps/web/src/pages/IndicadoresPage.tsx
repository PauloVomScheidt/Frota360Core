import { useState } from 'react'
import { pode } from '../auth/permissions'
import { useSession } from '../auth/useSession'
import { AppLayout, PageHeader } from '../components/AppLayout'
import { CartaoDoIndicador, SeletorDeMes } from '../components/Indicadores'
import { MetasFormulario } from '../components/MetasFormulario'
import {
  chaveDoMes,
  CUSTO_POR_KM,
  KM_SEM_ROTA,
  MANUTENCAO_NO_PRAZO,
  PRECO_DO_COMBUSTIVEL,
  USO_DA_FROTA,
} from '../lib/indicador'
import { useIndicador, useMesDoIndicador } from '../lib/useIndicador'

export function IndicadoresPage() {
  const user = useSession()
  const { meses, mes, mudarMes } = useMesDoIndicador()
  const [alterandoMetas, setAlterandoMetas] = useState(false)

  const manutencao = useIndicador(MANUTENCAO_NO_PRAZO, mes)
  const kmSemRota = useIndicador(KM_SEM_ROTA, mes)
  const combustivel = useIndicador(PRECO_DO_COMBUSTIVEL, mes)
  const uso = useIndicador(USO_DA_FROTA, mes)
  const custoPorKm = useIndicador(CUSTO_POR_KM, mes)

  const metas = manutencao.data &&
    kmSemRota.data &&
    combustivel.data &&
    uso.data &&
    custoPorKm.data && {
      manutencaoNoPrazo: manutencao.data.meta,
      kmSemRota: kmSemRota.data.meta,
      precoDoCombustivel: combustivel.data.meta,
      usoDaFrota: uso.data.meta,
      custoPorKm: custoPorKm.data.meta,
    }
  const detalhe = (caminho: string) => `/indicadores/${caminho}?mes=${chaveDoMes(mes)}`

  return (
    <AppLayout>
      <PageHeader
        titulo="Indicadores"
        subtitulo="A frota em números, com meta e comparação com o mês anterior."
        acoes={
          <>
            {metas && pode.alterarMetas(user?.role) && (
              <button type="button" className="btn btn-secondary" onClick={() => setAlterandoMetas(true)}>
                Alterar metas
              </button>
            )}
            <SeletorDeMes meses={meses} mes={mes} onMudar={mudarMes} />
          </>
        }
      />

      <div className="indicadores-grade">
        <CartaoDoIndicador definicao={MANUTENCAO_NO_PRAZO} query={manutencao} mes={mes} para={detalhe('manutencao')} />
        <CartaoDoIndicador
          definicao={KM_SEM_ROTA}
          query={kmSemRota}
          mes={mes}
          para="/rotas?aba=semRota"
          textoDoLink="Ver em Rotas"
        />
        <CartaoDoIndicador definicao={PRECO_DO_COMBUSTIVEL} query={combustivel} mes={mes} para={detalhe('combustivel')} />
        <CartaoDoIndicador definicao={USO_DA_FROTA} query={uso} mes={mes} para={detalhe('uso')} />
        <CartaoDoIndicador definicao={CUSTO_POR_KM} query={custoPorKm} mes={mes} para={detalhe('custo-por-km')} />
      </div>

      {alterandoMetas && metas && <MetasFormulario metas={metas} onFechar={() => setAlterandoMetas(false)} />}
    </AppLayout>
  )
}
