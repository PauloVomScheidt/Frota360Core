using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Rota.Request;
using Frota360.Application.DTOs.Rota.Response;

namespace Frota360.Application.UseCases.Rotas.Queries.GetCondutor
{
    public sealed record GetCondutorQuery(ConsultarCondutorRequest Data) : IQuery<CondutorNoMomentoResponse>;
}
