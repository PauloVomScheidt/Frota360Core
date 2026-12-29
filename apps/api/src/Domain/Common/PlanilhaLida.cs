namespace Frota360.Domain.Common
{
    public sealed record CelulaLida(string Texto, bool Numerica = false, bool Formula = false);

    /// <param name="Numero">A linha como o Excel a mostra, contando o cabeçalho.</param>
    /// <param name="Celulas">Por coluna, a partir de 1. Célula vazia não aparece.</param>
    public sealed record LinhaLida(int Numero, IReadOnlyDictionary<int, CelulaLida> Celulas);

    public sealed record AbaLida(string Nome, IReadOnlyList<LinhaLida> Linhas);

    /// <param name="DatasDesde1904">Arquivos de Excel antigos para Mac contam os dias a partir de 1904.</param>
    public sealed record PlanilhaLida(IReadOnlyList<AbaLida> Abas, bool DatasDesde1904);
}
