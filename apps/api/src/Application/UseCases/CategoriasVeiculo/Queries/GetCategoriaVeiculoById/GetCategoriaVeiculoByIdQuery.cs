using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.CategoriaVeiculo.Response;

namespace Frota360.Application.UseCases.CategoriasVeiculo.Queries.GetCategoriaVeiculoById
{
    public sealed record GetCategoriaVeiculoByIdQuery(int Id) : IQuery<CategoriaVeiculoResponse?>;
}
