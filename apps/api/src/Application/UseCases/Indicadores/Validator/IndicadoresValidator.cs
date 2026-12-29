using System.Linq.Expressions;
using FluentValidation;
using Frota360.Application.DTOs.Indicador.Request;

namespace Frota360.Application.UseCases.Indicadores.Validator
{
    public class ConsultarIndicadorValidator : AbstractValidator<ConsultarIndicadorRequest>
    {
        public ConsultarIndicadorValidator()
        {
            RuleFor(x => x.Mes)
                .InclusiveBetween(1, 12).WithMessage("O mês deve estar entre 1 e 12.");
            RuleFor(x => x.Ano)
                .InclusiveBetween(2000, 2100).WithMessage("O ano informado é inválido.");
            RuleFor(x => x)
                .Must(x => x.Ano is null == x.Mes is null).WithMessage("Informe o ano e o mês juntos.")
                .Must(x => x.Ano is not int ano || x.Mes is not int mes
                    || ano * 12 + mes <= DateTime.Now.Year * 12 + DateTime.Now.Month)
                .WithMessage("O mês não pode ser futuro.");
        }
    }

    public class AlterarMetasValidator : AbstractValidator<AlterarMetasRequest>
    {
        public AlterarMetasValidator()
        {
            Meta(x => x.ManutencaoNoPrazo, "manutenção no prazo");
            Meta(x => x.KmSemRota, "km sem rota");
            Meta(x => x.PrecoDoCombustivel, "preço do combustível");
            Meta(x => x.UsoDaFrota, "uso da frota");
            Meta(x => x.CustoPorKm, "custo por km");
        }

        private void Meta(Expression<Func<AlterarMetasRequest, int>> campo, string nome)
            => RuleFor(campo).InclusiveBetween(1, 100).WithMessage($"A meta de {nome} deve estar entre 1 e 100%.");
    }
}
