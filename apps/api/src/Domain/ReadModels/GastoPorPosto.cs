namespace Frota360.Domain.ReadModels
{
    /// <summary>O que a empresa pagou por um combustível em um posto, somado no período.</summary>
    public sealed record GastoPorPosto(
        int TipoCombustivelId,
        string TipoCombustivelNome,
        int PostoId,
        string PostoNome,
        decimal Litros,
        decimal Valor);
}
