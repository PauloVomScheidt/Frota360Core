namespace Frota360.Domain.Entities
{
    public class Veiculo
    {
        public int Id { get; set; }
        public int EmpresaId { get; set; }
        public string NomeVeiculo { get; set; } = string.Empty;
        public string MarcaVeiculo { get; set; } = string.Empty;
        public string Placa { get; set; } = string.Empty;
        /// <summary>Ano do modelo. Opcional.</summary>
        public int? Ano { get; set; }
        public int Quilometragem { get; set; }
        public string? UltimoMotorista { get; set; }
        public DateTime? DataUltimaViagem { get; set; }
        /// <summary>Em litros. Opcional: sem ela, os litros do abastecimento não são conferidos (RN29).</summary>
        public int? CapacidadeTanque { get; set; }
        public int? CategoriaVeiculoId { get; set; }
        public CategoriaVeiculo? Categoria { get; set; }
        public bool Ativo { get; set; } = true;
        public DateTime DataInclusao { get; set; }
    }
}
