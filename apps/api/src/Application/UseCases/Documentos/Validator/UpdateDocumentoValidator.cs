using FluentValidation;
using Frota360.Application.DTOs.Documento.Request;

namespace Frota360.Application.UseCases.Documentos.Validator
{
    public class UpdateDocumentoValidator : AbstractValidator<UpdateDocumentoRequest>
    {
        public UpdateDocumentoValidator()
        {
            RuleFor(x => x.Descricao).Descricao();
            RuleFor(x => x.DataVencimento).Vencimento();
        }
    }
}
