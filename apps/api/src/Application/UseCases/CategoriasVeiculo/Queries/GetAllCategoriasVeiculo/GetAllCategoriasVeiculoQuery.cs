using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.CategoriaVeiculo.Response;

namespace Frota360.Application.UseCases.CategoriasVeiculo.Queries.GetAllCategoriasVeiculo
{
    public sealed record GetAllCategoriasVeiculoQuery(bool ApenasAtivos = false) : IQuery<IEnumerable<CategoriaVeiculoResponse>>;
}
