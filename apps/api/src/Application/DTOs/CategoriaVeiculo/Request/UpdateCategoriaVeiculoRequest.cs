namespace Frota360.Application.DTOs.CategoriaVeiculo.Request
{
    public class UpdateCategoriaVeiculoRequest
    {
        public string Nome { get; set; } = string.Empty;
        public bool Ativo { get; set; } = true;
    }
}
