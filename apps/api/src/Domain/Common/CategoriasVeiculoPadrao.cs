namespace Frota360.Domain.Common
{
    /// <summary>Semeadas na empresa nova. As que já existiam receberam a mesma lista pela migration <c>CategoriaDeVeiculo</c>.</summary>
    public static class CategoriasVeiculoPadrao
    {
        public static readonly IReadOnlyList<string> Itens =
        [
            "Moto",
            "Carro",
            "Picape e utilitário leve",
            "Van e furgão",
            "Caminhão leve ou médio",
            "Caminhão pesado"
        ];
    }
}
