using FluentValidation;
using Frota360.Application.DTOs.Manutencao.Request;

namespace Frota360.Application.UseCases.Manutencoes.Validator
{
    public class RegistrarLoteRealizadoValidator : AbstractValidator<RegistrarLoteRealizadoRequest>
    {
        public RegistrarLoteRealizadoValidator()
        {
            RuleFor(x => x.TipoManutencaoId)
                .GreaterThan(0).WithMessage("Tipo de manutenção é obrigatório.");

            RuleFor(x => x.DataRealizacao)
                .NotEmpty().WithMessage("Data de realização é obrigatória.")
                .LessThanOrEqualTo(_ => DateTime.Now.Date.AddDays(1))
                .WithMessage("Data de realização não pode estar no futuro.");

            RuleFor(x => x.ValorTotal)
                .GreaterThanOrEqualTo(0).WithMessage("Valor total não pode ser negativo.")
                .LessThanOrEqualTo(99_999_999.99m).WithMessage("Valor total parece inválido.");

            RuleFor(x => x.Observacao)
                .MaximumLength(500).WithMessage("Observação deve ter no máximo 500 caracteres.");

            RuleFor(x => x.Itens).ExigirVeiculosDoLote(i => i.VeiculoId);

            RuleForEach(x => x.Itens).ChildRules(item =>
            {
                item.RuleFor(i => i.QuilometragemRealizada)
                    .GreaterThan(0).WithMessage("Quilometragem realizada é obrigatória.")
                    .LessThanOrEqualTo(2_000_000).WithMessage("Quilometragem realizada parece inválida.");

                item.RuleFor(i => i.Proxima!.QuilometragemPrevista)
                    .LessThanOrEqualTo(2_000_000).WithMessage("Quilometragem da próxima manutenção parece inválida.")
                    .When(i => i.Proxima is not null);
            });
        }
    }
}
