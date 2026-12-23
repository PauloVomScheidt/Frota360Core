using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Documento.Request;
using Frota360.Application.DTOs.Documento.Response;

namespace Frota360.Application.UseCases.Documentos.Commands.CreateDocumento
{
    public sealed record CreateDocumentoCommand(CreateDocumentoRequest Data) : ICommand<DocumentoResponse>;
}
