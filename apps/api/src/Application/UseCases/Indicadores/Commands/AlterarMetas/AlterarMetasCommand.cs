using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Indicador.Request;

namespace Frota360.Application.UseCases.Indicadores.Commands.AlterarMetas
{
    public sealed record AlterarMetasCommand(AlterarMetasRequest Data) : ICommand<bool>;
}
