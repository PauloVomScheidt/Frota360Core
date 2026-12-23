using FluentValidation;

namespace Frota360.Application.UseCases.Manutencoes.Validator
{
    public static class ValidacaoDoLote
    {
        public static void ExigirVeiculosDoLote<T, TItem>(this IRuleBuilderInitial<T, List<TItem>> regra, Func<TItem, int> veiculoId)
            => regra.Cascade(CascadeMode.Stop)
                .NotEmpty().WithMessage("Selecione ao menos um veículo.")
                .Must(itens => itens.Count <= RegrasDeLote.LimiteDeVeiculos)
                .WithMessage($"O lote aceita até {RegrasDeLote.LimiteDeVeiculos} veículos.")
                .Must(itens => itens.TrueForAll(i => i is not null && veiculoId(i) > 0)).WithMessage("Veículo é obrigatório.")
                .Must(itens => itens.DistinctBy(veiculoId).Count() == itens.Count)
                .WithMessage("O mesmo veículo aparece mais de uma vez no lote.");
    }
}
