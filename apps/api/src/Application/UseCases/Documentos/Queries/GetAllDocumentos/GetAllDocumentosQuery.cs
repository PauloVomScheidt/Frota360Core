using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Documento.Response;

namespace Frota360.Application.UseCases.Documentos.Queries.GetAllDocumentos
{
    public sealed record GetAllDocumentosQuery() : IQuery<IEnumerable<DocumentoResponse>>;
}
