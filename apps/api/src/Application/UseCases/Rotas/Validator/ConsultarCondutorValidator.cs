using FluentValidation;
using Frota360.Application.DTOs.Rota.Request;

namespace Frota360.Application.UseCases.Rotas.Validator
{
    public class ConsultarCondutorValidator : AbstractValidator<ConsultarCondutorRequest>
    {
        public ConsultarCondutorValidator()
        {
            RuleFor(x => x.VeiculoId)
                .GreaterThan(0).WithMessage("Veículo é obrigatório.");

            RuleFor(x => x.Momento)
                .NotEmpty().WithMessage("Data e hora são obrigatórias.")
                .LessThanOrEqualTo(_ => DateTime.Now.AddMinutes(5)).WithMessage("A data e hora não podem estar no futuro.");
        }
    }
}
