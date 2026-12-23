using FluentValidation;

namespace Frota360.Application.UseCases.Documentos.Validator
{
    internal static class RegrasDosCampos
    {
        public static void Descricao<T>(this IRuleBuilder<T, string?> regra)
            => regra.MaximumLength(100).WithMessage("A descrição deve ter no máximo 100 caracteres.");

        /// <summary>A faixa larga só pega ano digitado errado: documento já vencido pode ser cadastrado.</summary>
        public static void Vencimento<T>(this IRuleBuilder<T, DateTime> regra)
            => regra.InclusiveBetween(new DateTime(2000, 1, 1), DateTime.Now.Date.AddYears(20))
                    .WithMessage("Data de vencimento inválida. Confira o ano.");
    }
}
