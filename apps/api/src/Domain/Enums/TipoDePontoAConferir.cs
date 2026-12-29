namespace Frota360.Domain.Enums
{
    /// <summary>O que pode deixar um número incompleto (RN38).</summary>
    public enum TipoDePontoAConferir
    {
        ManutencaoSemCusto,
        VeiculoSemAbastecimento,
        RotaAberta,
        KmSemRota,
        AbastecimentoNaoConferido,
        PoucosAbastecimentos,
        ManutencaoSemPrevisao,
        CombustivelEmUmPosto,
        VeiculoSemCategoria
    }
}
