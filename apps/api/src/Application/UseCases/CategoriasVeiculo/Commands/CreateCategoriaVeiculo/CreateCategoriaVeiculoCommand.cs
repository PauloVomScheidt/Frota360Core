using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.CategoriaVeiculo.Request;
using Frota360.Application.DTOs.CategoriaVeiculo.Response;

namespace Frota360.Application.UseCases.CategoriasVeiculo.Commands.CreateCategoriaVeiculo
{
    public sealed record CreateCategoriaVeiculoCommand(CreateCategoriaVeiculoRequest Data) : ICommand<CategoriaVeiculoResponse>;
}
