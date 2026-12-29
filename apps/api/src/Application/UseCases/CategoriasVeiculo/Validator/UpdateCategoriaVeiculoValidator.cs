using FluentValidation;
using Frota360.Application.DTOs.CategoriaVeiculo.Request;

namespace Frota360.Application.UseCases.CategoriasVeiculo.Validator
{
    public class UpdateCategoriaVeiculoValidator : AbstractValidator<UpdateCategoriaVeiculoRequest>
    {
        public UpdateCategoriaVeiculoValidator()
        {
            RuleFor(x => x.Nome)
                .NotEmpty().WithMessage("Nome é obrigatório.")
                .MaximumLength(100).WithMessage("Nome deve ter no máximo 100 caracteres.");
        }
    }
}
