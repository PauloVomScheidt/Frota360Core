import { categoriasVeiculoApi } from '../api/categoriasVeiculo'
import type { CategoriaVeiculoResponse } from '../api/types'
import { pode } from '../auth/permissions'
import { CatalogoSimples } from '../components/CatalogoSimples'

export function CategoriasVeiculoPage() {
  return (
    <CatalogoSimples<CategoriaVeiculoResponse>
      api={categoriasVeiculoApi}
      chave="categoriasVeiculo"
      palavras={{
        coluna: 'Categoria',
        novo: 'Nova categoria',
        comArtigo: 'a categoria',
        doItem: 'da categoria',
        plural: 'categorias',
        ativo: 'Ativa',
        inativo: 'Inativa',
      }}
      invalidarTambem={['veiculos']}
      podeEditar={pode.editarCategoriasVeiculo}
      idCampos="CategoriaVeiculo"
      titulo="Categorias de veículo"
      subtitulo="Agrupam veículos parecidos, para comparar custo e consumo entre eles."
      tituloNovo="Nova categoria de veículo"
      tituloEdicao="Editar categoria de veículo"
      placeholder="Ex.: Van e furgão"
      nota="O nome é único por empresa. Categoria inativa some do cadastro de veículo, mas continua em quem já a tem."
      textoErro="Não foi possível carregar as categorias de veículo."
      textoVazio="Nenhuma categoria cadastrada ainda."
      tituloExclusao="Excluir categoria de veículo"
      mensagemExclusao={(nome) =>
        `"${nome}" será removida do catálogo. Se já houver veículos nesta categoria, a exclusão é recusada. Nesse caso, inative-a.`
      }
    />
  )
}
