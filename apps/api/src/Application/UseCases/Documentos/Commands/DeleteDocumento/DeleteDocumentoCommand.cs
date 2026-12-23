using Frota360.Application.Abstractions.Messaging;

namespace Frota360.Application.UseCases.Documentos.Commands.DeleteDocumento
{
    public sealed record DeleteDocumentoCommand(int Id) : ICommand<bool>;
}
