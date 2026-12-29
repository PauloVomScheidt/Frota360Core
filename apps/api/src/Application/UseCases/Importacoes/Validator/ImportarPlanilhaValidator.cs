using FluentValidation;
using Frota360.Application.DTOs.Importacao.Request;

namespace Frota360.Application.UseCases.Importacoes.Validator
{
    public class ImportarPlanilhaValidator : AbstractValidator<ImportarPlanilhaRequest>
    {
        // Todo .xlsx é um zip, e todo zip com conteúdo começa assim. A extensão não prova nada.
        private static readonly byte[] AssinaturaZip = [0x50, 0x4B, 0x03, 0x04];

        public ImportarPlanilhaValidator()
        {
            RuleFor(x => x.Arquivo)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithMessage("Escolha a planilha.")
                .Must(a => a.Length <= LayoutDaPlanilha.TamanhoMaximo).WithMessage("A planilha deve ter até 2 MB.")
                .Must(a => a.AsSpan().StartsWith(AssinaturaZip)).WithMessage("O arquivo não é uma planilha .xlsx.");
        }
    }
}
