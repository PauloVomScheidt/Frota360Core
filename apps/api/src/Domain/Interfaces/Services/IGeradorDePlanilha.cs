using Frota360.Domain.Common;

namespace Frota360.Domain.Interfaces.Services
{
    public interface IGeradorDePlanilha
    {
        /// <summary>Um .xlsx de uma aba só, com cabeçalho fixo e filtro. Valor nulo vira célula vazia.</summary>
        byte[] Gerar<T>(string aba, IReadOnlyList<ColunaPlanilha<T>> colunas, IReadOnlyCollection<T> linhas);

        byte[] Gerar(IReadOnlyList<AbaDePlanilha> abas);
    }
}
