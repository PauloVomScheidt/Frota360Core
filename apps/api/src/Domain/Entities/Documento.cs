using Frota360.Domain.Enums;

namespace Frota360.Domain.Entities
{
    /// <summary>
    /// Vencimento de um documento, de um veículo <b>ou</b> de um motorista. Renovar é trocar a data
    /// neste mesmo registro; a anterior fica na auditoria.
    /// </summary>
    public class Documento
    {
        public int Id { get; set; }
        public int EmpresaId { get; set; }
        public TipoDocumento Tipo { get; set; }
        public int? VeiculoId { get; set; }
        public int? MotoristaId { get; set; }

        /// <summary>Dá nome ao tipo <c>Outro</c>. Na CNH fica sempre nula: dela só se guarda a validade.</summary>
        public string? Descricao { get; set; }

        public DateTime DataVencimento { get; set; }
        public DateTime DataInclusao { get; set; }

        public Veiculo? Veiculo { get; set; }
        public Usuario? Motorista { get; set; }
    }
}
