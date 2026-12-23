using FluentValidation;
using Frota360.Application.DTOs.Manutencao.Request;

namespace Frota360.Application.UseCases.Manutencoes.Validator
{
    public class AgendarLoteValidator : AbstractValidator<AgendarLoteRequest>
    {
        public AgendarLoteValidator()
        {
            RuleFor(x => x.TipoManutencaoId)
                .GreaterThan(0).WithMessage("Tipo de manutenção é obrigatório.");

            RuleFor(x => x.DataPrevista)
                .GreaterThanOrEqualTo(_ => DateTime.Now.Date)
                .WithMessage("Data prevista não pode estar no passado.")
                .When(x => x.DataPrevista.HasValue);

            RuleFor(x => x.Observacao)
                .MaximumLength(500).WithMessage("Observação deve ter no máximo 500 caracteres.");

            RuleFor(x => x.Itens).ExigirVeiculosDoLote(i => i.VeiculoId);

            RuleForEach(x => x.Itens).ChildRules(item =>
                item.RuleFor(i => i.QuilometragemPrevista)
                    .GreaterThan(0).WithMessage("Quilometragem prevista deve ser maior que zero.")
                    .LessThanOrEqualTo(2_000_000).WithMessage("Quilometragem prevista parece inválida."));
        }
    }
}
