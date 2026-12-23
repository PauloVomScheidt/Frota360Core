using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Documento.Response;

namespace Frota360.Application.UseCases.Documentos.Queries.GetResumoDocumentos
{
    public sealed record GetResumoDocumentosQuery() : IQuery<ResumoDocumentosResponse>;
}
