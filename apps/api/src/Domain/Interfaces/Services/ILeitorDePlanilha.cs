using Frota360.Domain.Common;

namespace Frota360.Domain.Interfaces.Services
{
    public interface ILeitorDePlanilha
    {
        /// <summary>
        /// Lê só as abas pedidas de um .xlsx de origem não confiável. Lança
        /// <see cref="PlanilhaInvalidaException"/> para tudo que não for uma planilha comum e pequena.
        /// </summary>
        PlanilhaLida Ler(byte[] conteudo, IReadOnlyCollection<string> abas, int limiteDeLinhas);
    }
}
