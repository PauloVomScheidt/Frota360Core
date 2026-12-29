using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Importacao.Request;
using Frota360.Application.DTOs.Importacao.Response;

namespace Frota360.Application.UseCases.Importacoes.Queries.ConferirPlanilha
{
    public sealed record ConferirPlanilhaQuery(ImportarPlanilhaRequest Data) : IQuery<ImportacaoConferidaResponse>;
}
