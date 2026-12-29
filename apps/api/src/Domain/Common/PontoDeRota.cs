namespace Frota360.Domain.Common
{
    /// <summary>O mínimo de uma rota para achar os km que o veículo andou sem nenhuma (RN31).</summary>
    public sealed record PontoDeRota(
        int Id,
        int VeiculoId,
        DateTime DataInicio,
        DateTime? DataFim,
        int KmInicial,
        int? KmFinal,
        int? KmSemRotaExplicado,
        string? ExplicacaoKmSemRota)
    {
        public bool Aberta => DataFim is null && KmFinal is null;
    }
}
