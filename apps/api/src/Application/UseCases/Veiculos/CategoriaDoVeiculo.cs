using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Veiculos
{
    public static class CategoriaDoVeiculo
    {
        /// <summary>RN33: a categoria é opcional, e a inativa só continua em quem já a tinha.</summary>
        public static async Task<CategoriaVeiculo?> ResolverAsync(ICategoriaVeiculoRepository repository, int empresaId, int? id, int? atualId = null)
        {
            if (id is null)
                return null;

            var categoria = await repository.GetByIdAsync(id.Value, empresaId)
                ?? throw new InvalidOperationException("Categoria de veículo não encontrada.");

            if (!categoria.Ativo && categoria.Id != atualId)
                throw new InvalidOperationException($"A categoria \"{categoria.Nome}\" está inativa. Escolha outra.");

            return categoria;
        }
    }
}
