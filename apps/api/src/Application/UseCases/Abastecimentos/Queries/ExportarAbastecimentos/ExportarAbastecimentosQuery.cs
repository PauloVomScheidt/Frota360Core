using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Exportacao;
using Frota360.Application.DTOs.Abastecimento.Request;

namespace Frota360.Application.UseCases.Abastecimentos.Queries.ExportarAbastecimentos
{
    public sealed record ExportarAbastecimentosQuery(ConsultarAbastecimentosRequest Filtro) : IQuery<ArquivoExportado>;
}
