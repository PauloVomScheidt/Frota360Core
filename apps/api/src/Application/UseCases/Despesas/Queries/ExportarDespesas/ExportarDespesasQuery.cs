using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Exportacao;
using Frota360.Application.DTOs.Despesa.Request;

namespace Frota360.Application.UseCases.Despesas.Queries.ExportarDespesas
{
    public sealed record ExportarDespesasQuery(ConsultarDespesasRequest Filtro) : IQuery<ArquivoExportado>;
}
