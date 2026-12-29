using Frota360.Application.Abstractions.Messaging;

namespace Frota360.Application.UseCases.Abastecimentos.Commands.ConferirAbastecimento
{
    public sealed record ConferirAbastecimentoCommand(int Id) : ICommand<bool>;
}
