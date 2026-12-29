using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Exportacao;

namespace Frota360.Application.UseCases.Importacoes.Queries.GetModeloDeImportacao
{
    public sealed record GetModeloDeImportacaoQuery : IQuery<ArquivoExportado>;
}
