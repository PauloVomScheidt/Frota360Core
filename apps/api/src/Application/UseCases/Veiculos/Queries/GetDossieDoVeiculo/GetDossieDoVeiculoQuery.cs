using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Veiculo.Response;

namespace Frota360.Application.UseCases.Veiculos.Queries.GetDossieDoVeiculo
{
    /// <param name="Interno">Inclui custo e observação das manutenções.</param>
    public sealed record GetDossieDoVeiculoQuery(int Id, bool Interno) : IQuery<DossieDoVeiculoResponse?>;
}
