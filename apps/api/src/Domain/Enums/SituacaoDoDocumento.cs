namespace Frota360.Domain.Enums
{
    /// <summary>Na ordem de urgência em que a lista é exibida. Nunca é gravada: sai da data a cada leitura.</summary>
    public enum SituacaoDoDocumento
    {
        Vencido,
        Vencendo,
        EmDia,

        /// <summary>O veículo está inativo ou a pessoa deixou de ser motorista (RN27).</summary>
        SemAviso
    }
}
