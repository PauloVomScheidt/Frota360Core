using FluentValidation;
using Frota360.Application.DTOs.Documento.Request;
using Frota360.Domain.Enums;

namespace Frota360.Application.UseCases.Documentos.Validator
{
    public class CreateDocumentoValidator : AbstractValidator<CreateDocumentoRequest>
    {
        public CreateDocumentoValidator()
        {
            RuleFor(x => x.Tipo)
                .IsEnumName(typeof(TipoDocumento))
                .WithMessage($"Tipo inválido. Valores aceitos: {string.Join(", ", Enum.GetNames<TipoDocumento>())}.");

            RuleFor(x => x.VeiculoId)
                .GreaterThan(0).WithMessage("Veículo é obrigatório.")
                .NotNull().WithMessage("Veículo é obrigatório.")
                .When(x => x.Tipo is nameof(TipoDocumento.Licenciamento) or nameof(TipoDocumento.Seguro));

            RuleFor(x => x.MotoristaId)
                .GreaterThan(0).WithMessage("Motorista é obrigatório.")
                .NotNull().WithMessage("Motorista é obrigatório.")
                .When(x => x.Tipo == nameof(TipoDocumento.Cnh));

            RuleFor(x => x.VeiculoId)
                .Must((x, _) => x.VeiculoId.HasValue ^ x.MotoristaId.HasValue)
                .WithMessage("Informe o veículo ou o motorista, e só um dos dois.");

            RuleFor(x => x.Descricao).Descricao();
            RuleFor(x => x.DataVencimento).Vencimento();
        }
    }
}
