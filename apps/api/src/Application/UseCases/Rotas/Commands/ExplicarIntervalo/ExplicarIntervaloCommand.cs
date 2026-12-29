using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Rota.Request;

namespace Frota360.Application.UseCases.Rotas.Commands.ExplicarIntervalo
{
    /// <param name="RotaId">A rota que abriu depois do intervalo.</param>
    public sealed record ExplicarIntervaloCommand(int RotaId, ExplicarIntervaloRequest Data) : ICommand<bool>;
}
