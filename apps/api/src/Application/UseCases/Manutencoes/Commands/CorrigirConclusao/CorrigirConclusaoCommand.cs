using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Manutencao.Request;
using Frota360.Application.DTOs.Manutencao.Response;

namespace Frota360.Application.UseCases.Manutencoes.Commands.CorrigirConclusao
{
    public sealed record CorrigirConclusaoCommand(int Id, ConcluirManutencaoRequest Data) : ICommand<ManutencaoResponse?>;
}
