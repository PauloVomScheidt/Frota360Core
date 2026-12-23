using Frota360.Domain.Entities;

namespace Frota360.Application.UseCases.Despesas
{
    public static class RegrasDeDespesa
    {
        /// <summary>
        /// RN21. Vale também na correção: ao contrário do tipo inativo, a pendência se resolve
        /// no próprio formulário, escolhendo o motorista.
        /// </summary>
        public static void ExigirMotoristaQuandoOTipoPede(TipoDespesa tipo, int? motoristaId)
        {
            if (tipo.ExigeMotorista && motoristaId is null)
                throw new InvalidOperationException($"O tipo \"{tipo.Nome}\" exige um motorista.");
        }
    }
}
