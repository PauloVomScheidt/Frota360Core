using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Exportacao;
using Frota360.Application.DTOs.Manutencao.Request;

namespace Frota360.Application.UseCases.Manutencoes.Queries.ExportarManutencoes
{
    public sealed record ExportarManutencoesQuery(ExportarManutencoesRequest Filtro) : IQuery<ArquivoExportado>;
}
