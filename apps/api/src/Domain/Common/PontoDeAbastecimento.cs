namespace Frota360.Domain.Common
{
    /// <summary>O mínimo de um abastecimento para conferi-lo contra o histórico do veículo (RN29).</summary>
    public sealed record PontoDeAbastecimento(
        int Id,
        int VeiculoId,
        DateTime Data,
        int Odometro,
        decimal Litros,
        int? CapacidadeTanque,
        bool Conferido,
        int TipoCombustivelId = 0,
        int PostoId = 0);
}
