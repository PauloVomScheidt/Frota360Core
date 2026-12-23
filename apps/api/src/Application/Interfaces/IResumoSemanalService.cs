namespace Frota360.Application.Interfaces
{
    public interface IResumoSemanalService
    {
        /// <summary>Envia o resumo da semana a quem ainda não o recebeu, em todas as empresas ativas. Pode ser repetido.</summary>
        Task EnviarPendentesAsync(DateTime semana, CancellationToken cancellationToken = default);
    }
}
