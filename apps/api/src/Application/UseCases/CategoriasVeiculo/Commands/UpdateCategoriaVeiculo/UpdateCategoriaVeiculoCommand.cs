using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.CategoriaVeiculo.Request;
using Frota360.Application.DTOs.CategoriaVeiculo.Response;

namespace Frota360.Application.UseCases.CategoriasVeiculo.Commands.UpdateCategoriaVeiculo
{
    public sealed record UpdateCategoriaVeiculoCommand(int Id, UpdateCategoriaVeiculoRequest Data) : ICommand<CategoriaVeiculoResponse?>;
}
