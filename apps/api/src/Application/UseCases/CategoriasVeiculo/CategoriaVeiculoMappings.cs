using Frota360.Application.DTOs.CategoriaVeiculo.Response;
using Frota360.Domain.Entities;

namespace Frota360.Application.UseCases.CategoriasVeiculo
{
    public static class CategoriaVeiculoMappings
    {
        public static CategoriaVeiculoResponse ToResponse(this CategoriaVeiculo t) => new()
        {
            Id = t.Id,
            Nome = t.Nome,
            Ativo = t.Ativo,
            DataInclusao = t.DataInclusao
        };
    }
}
