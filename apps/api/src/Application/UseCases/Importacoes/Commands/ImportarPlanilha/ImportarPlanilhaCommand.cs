using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Importacao.Request;
using Frota360.Application.DTOs.Importacao.Response;

namespace Frota360.Application.UseCases.Importacoes.Commands.ImportarPlanilha
{
    public sealed record ImportarPlanilhaCommand(ImportarPlanilhaRequest Data) : ICommand<ImportacaoConcluidaResponse>;
}
