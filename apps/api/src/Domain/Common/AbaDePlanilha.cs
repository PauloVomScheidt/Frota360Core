namespace Frota360.Domain.Common
{
    public sealed record AbaDePlanilha(
        string Nome,
        IReadOnlyList<ColunaPlanilha<object?[]>> Colunas,
        IReadOnlyCollection<object?[]> Linhas,
        string? CorDaGuia = null);
}
