namespace Frota360.Domain.Entities
{
    /// <summary>Reserva do resumo semanal de um usuário, gravada antes do envio para que ele não saia duas vezes (RN25).</summary>
    public class EnvioResumoSemanal
    {
        public int Id { get; set; }
        public int UsuarioId { get; set; }

        /// <summary>A segunda-feira do envio, sem hora.</summary>
        public DateTime Semana { get; set; }
        public DateTime DataInclusao { get; set; }
    }
}
