using Frota360.Application.Abstractions.Messaging;

namespace Frota360.Application.UseCases.Abastecimentos.Queries.GetConferencia
{
    /// <summary>Os avisos que um lançamento ainda não gravado geraria (RN29).</summary>
    public sealed record GetConferenciaQuery(int VeiculoId, int Odometro, decimal Litros, DateTime Data, int? IgnorarId = null)
        : IQuery<IReadOnlyList<string>>;
}
