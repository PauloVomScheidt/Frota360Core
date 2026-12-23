using Frota360.Application.DTOs.Documento.Response;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;

namespace Frota360.Application.UseCases.Documentos
{
    public static class DocumentoMappings
    {
        public static DocumentoResponse ToResponse(this Documento d) => new()
        {
            Id = d.Id,
            Tipo = d.Tipo.ToString(),
            VeiculoId = d.VeiculoId,
            VeiculoNome = d.Veiculo?.NomeVeiculo,
            VeiculoPlaca = d.Veiculo?.Placa,
            MotoristaId = d.MotoristaId,
            MotoristaNome = d.Motorista?.Nome,
            Descricao = d.Descricao,
            DataVencimento = d.DataVencimento,
            DiasRestantes = d.DiasRestantes(),
            Situacao = d.Situacao().ToString(),
            DataInclusao = d.DataInclusao
        };

        /// <summary>RN27.</summary>
        public static SituacaoDoDocumento Situacao(this Documento d)
        {
            var donoEmAtividade = d.Veiculo?.Ativo ?? d.Motorista is { Ativo: true, Role: Roles.Motorista };
            if (!donoEmAtividade)
                return SituacaoDoDocumento.SemAviso;

            return d.DiasRestantes() switch
            {
                < 0 => SituacaoDoDocumento.Vencido,
                <= RegrasDeDocumento.FaixaAvisoDias => SituacaoDoDocumento.Vencendo,
                _ => SituacaoDoDocumento.EmDia
            };
        }

        public static ResumoDocumentosResponse Resumir(this IReadOnlyCollection<Documento> documentos)
        {
            var vencidos = documentos.Where(d => d.Situacao() == SituacaoDoDocumento.Vencido).ToList();
            var vencendo = documentos.Where(d => d.Situacao() == SituacaoDoDocumento.Vencendo).ToList();

            return new ResumoDocumentosResponse
            {
                Vencidos = vencidos.Count,
                Vencendo = vencendo.Count,
                Urgentes = vencidos.Concat(vencendo)
                    .OrderBy(d => d.DataVencimento)
                    .ThenBy(d => d.Id)
                    .Take(RegrasDeDocumento.LimiteUrgentes)
                    .Select(ToResponse)
                    .ToList()
            };
        }

        /// <summary>"licenciamento do veículo ABC1D23", "CNH de Ana".</summary>
        public static string Identificar(this Documento d)
        {
            var nome = d.Tipo switch
            {
                TipoDocumento.Cnh => "CNH",
                TipoDocumento.Outro => d.Descricao,
                _ => d.Tipo.ToString().ToLowerInvariant()
            };
            return d.Veiculo is null ? $"{nome} de {d.Motorista?.Nome}" : $"{nome} do veículo {d.Veiculo.Placa}";
        }

        private static int DiasRestantes(this Documento d) => (d.DataVencimento.Date - DateTime.Now.Date).Days;
    }
}
