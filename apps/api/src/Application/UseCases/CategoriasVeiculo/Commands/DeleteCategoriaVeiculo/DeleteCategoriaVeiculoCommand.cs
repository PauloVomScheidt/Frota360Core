using Frota360.Application.Abstractions.Messaging;

namespace Frota360.Application.UseCases.CategoriasVeiculo.Commands.DeleteCategoriaVeiculo
{
    public sealed record DeleteCategoriaVeiculoCommand(int Id) : ICommand<bool>;
}
