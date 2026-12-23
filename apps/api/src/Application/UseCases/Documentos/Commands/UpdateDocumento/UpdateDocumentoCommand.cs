using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Documento.Request;
using Frota360.Application.DTOs.Documento.Response;

namespace Frota360.Application.UseCases.Documentos.Commands.UpdateDocumento
{
    public sealed record UpdateDocumentoCommand(int Id, UpdateDocumentoRequest Data) : ICommand<DocumentoResponse?>;
}
