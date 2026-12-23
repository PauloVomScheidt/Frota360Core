using FluentValidation;
using Frota360.Application.DTOs.TipoManutencao.Request;

namespace Frota360.Application.UseCases.TiposManutencao.Validator
{
    public class CreateTipoManutencaoValidator : AbstractValidator<CreateTipoManutencaoRequest>
    {
        public CreateTipoManutencaoValidator()
        {
            RuleFor(x => x.Nome)
                .NotEmpty().WithMessage("Nome é obrigatório.")
                .MaximumLength(100).WithMessage("Nome deve ter no máximo 100 caracteres.");

            RuleFor(x => x.IntervaloKm)
                .GreaterThan(0).WithMessage("Intervalo em km deve ser maior que zero.")
                .When(x => x.IntervaloKm.HasValue);

            RuleFor(x => x.IntervaloMeses)
                .InclusiveBetween(1, 120).WithMessage("Intervalo em meses deve ficar entre 1 e 120.")
                .When(x => x.IntervaloMeses.HasValue);
        }
    }
}
