using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Exportacao;
using Frota360.Application.DTOs.Custo.Request;

namespace Frota360.Application.UseCases.Custos.Queries.ExportarCustos
{
    public sealed record ExportarCustosQuery(ConsultarCustosRequest Filtro) : IQuery<ArquivoExportado>;
}
