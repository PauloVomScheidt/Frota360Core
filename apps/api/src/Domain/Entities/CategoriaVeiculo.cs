namespace Frota360.Domain.Entities
{
    public class CategoriaVeiculo
    {
        public int Id { get; set; }
        public int EmpresaId { get; set; }
        public string Nome { get; set; } = string.Empty;

        public bool Ativo { get; set; } = true;

        public DateTime DataInclusao { get; set; }
    }
}
