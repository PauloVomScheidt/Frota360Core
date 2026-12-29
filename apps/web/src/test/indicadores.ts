import type {
  CustoPorKmResponse,
  KmSemRotaResponse,
  ManutencaoNoPrazoResponse,
  PrecoDoCombustivelResponse,
  UsoDaFrotaResponse,
} from '../api/types'

const mes = { ano: 2026, mes: 12, pontosAConferir: [] }

export const MANUTENCAO: ManutencaoNoPrazoResponse = {
  ...mes, meta: 90, noPrazo: 1, total: 3, percentual: 33.3, percentualMesAnterior: 85.7, manutencoes: [],
}

export const KM: KmSemRotaResponse = {
  ...mes, meta: 5, intervalos: 2, kmSemExplicacao: 150, kmTotal: 4_000, percentual: 3.8, percentualMesAnterior: 0,
}

export const COMBUSTIVEL: PrecoDoCombustivelResponse = {
  ...mes,
  meta: 3,
  percentual: 5,
  percentualMesAnterior: null,
  valorAMais: 60,
  postos: [
    { tipoCombustivelId: 1, tipoCombustivelNome: 'Diesel S10', postoId: 1, postoNome: 'Posto Sul', litros: 100, valor: 600, precoMedio: 6, valorAMais: 0 },
    { tipoCombustivelId: 1, tipoCombustivelNome: 'Diesel S10', postoId: 2, postoNome: 'Posto Norte', litros: 100, valor: 660, precoMedio: 6.6, valorAMais: 60 },
    { tipoCombustivelId: 2, tipoCombustivelNome: 'Etanol', postoId: 1, postoNome: 'Posto Leste', litros: 10, valor: 41.25, precoMedio: 4.125, valorAMais: null },
  ],
  rendimento: [],
}

export const USO: UsoDaFrotaResponse = {
  ...mes,
  meta: 70,
  percentual: 75,
  percentualMesAnterior: 60,
  diasComRota: 30,
  diasUteis: 40,
  veiculos: [
    { veiculoId: 1, veiculoNome: 'Strada', veiculoPlaca: 'ABC1D01', diasComRota: 10, diasUteis: 20, percentual: 50 },
    { veiculoId: 2, veiculoNome: 'Atego', veiculoPlaca: 'ABC1D02', diasComRota: 20, diasUteis: 20, percentual: 100 },
  ],
}

const custo = { veiculoPlaca: 'ABC1D01', categoriaNome: 'Van', custo: 1_000, km: 500, acima: false }

export const CUSTO: CustoPorKmResponse = {
  ...mes,
  meta: 20,
  acima: 1,
  acimaMesAnterior: 0,
  comparados: 2,
  pontosAConferir: [
    { tipo: 'VeiculoSemCategoria', quantidade: 3, texto: '3 veículos sem categoria ficam fora da comparação.' },
    { tipo: 'ManutencaoSemCusto', quantidade: 1, texto: '1 manutenção concluída está sem custo. O custo real é maior.' },
  ],
  veiculos: [
    { ...custo, veiculoId: 1, veiculoNome: 'Master', custoPorKm: 2, mediaDaCategoria: 1.5, diferenca: 33.3, acima: true },
    { ...custo, veiculoId: 2, veiculoNome: 'Ducato', custoPorKm: 1, mediaDaCategoria: 1.5, diferenca: -33.3 },
    { ...custo, veiculoId: 3, veiculoNome: 'Fiorino', categoriaNome: 'Utilitário', custoPorKm: 1, mediaDaCategoria: null, diferenca: null },
  ],
}
