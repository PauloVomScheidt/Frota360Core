using FluentValidation;
using Frota360.Application.DTOs.Rota.Request;

namespace Frota360.Application.UseCases.Rotas.Validator
{
    public class ExplicarIntervaloValidator : AbstractValidator<ExplicarIntervaloRequest>
    {
        public ExplicarIntervaloValidator()
        {
            RuleFor(x => x.Explicacao)
                .NotEmpty().WithMessage("Escreva o que explica essa quilometragem.")
                .MaximumLength(200).WithMessage("A explicação deve ter no máximo 200 caracteres.");
        }
    }
}
