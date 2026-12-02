using FluentValidation;
using Frota360.Application.DTOs.Usuario.Request;

namespace Frota360.Application.Validators.Usuario
{
    /// <summary>
    /// A força da nova senha segue a do <c>RedefinirSenhaValidator</c> e a do aceite de convite.
    /// </summary>
    public class AlterarSenhaValidator : AbstractValidator<AlterarSenhaRequest>
    {
        public AlterarSenhaValidator()
        {
            RuleFor(x => x.SenhaAtual)
                .NotEmpty().WithMessage("Informe a senha atual.");

            RuleFor(x => x.NovaSenha)
                .NotEmpty().WithMessage("Senha é obrigatória.")
                .MinimumLength(6).WithMessage("Senha deve ter no mínimo 6 caracteres.")
                .Matches("[A-Z]").WithMessage("Senha deve ter ao menos uma letra maiúscula.")
                .Matches("[0-9]").WithMessage("Senha deve ter ao menos um número.")
                .NotEqual(x => x.SenhaAtual).WithMessage("A nova senha deve ser diferente da atual.");

            RuleFor(x => x.ConfirmacaoSenha)
                .Equal(x => x.NovaSenha).WithMessage("A confirmação não confere com a nova senha.");
        }
    }
}
