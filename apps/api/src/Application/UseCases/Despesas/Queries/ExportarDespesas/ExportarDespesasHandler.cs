using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Exportacao;
using Frota360.Application.DTOs.Despesa.Response;
using Frota360.Application.UseCases.Despesas.Queries.GetAllDespesas;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Despesas.Queries.ExportarDespesas
{
    public sealed class ExportarDespesasHandler(IDespesaRepository repository,
        IGeradorDePlanilha gerador,
        ICurrentUserService currentUser,
        ILogger<ExportarDespesasHandler> logger)
        : IQueryHandler<ExportarDespesasQuery, ArquivoExportado>
    {
        private static readonly ColunaPlanilha<DespesaResponse>[] Colunas =
        [
            new("Data", FormatoDeCelula.Data, x => x.DataDespesa, 12),
            new("Placa", FormatoDeCelula.Texto, x => x.VeiculoPlaca, 11),
            new("Veículo", FormatoDeCelula.Texto, x => x.VeiculoNome, 26),
            new("Tipo", FormatoDeCelula.Texto, x => x.TipoDespesaNome, 24),
            new("Motorista", FormatoDeCelula.Texto, x => x.MotoristaNome, 26),
            new("Valor", FormatoDeCelula.Moeda, x => x.Valor, 15),
            new("Observação", FormatoDeCelula.Texto, x => x.Observacao, 50)
        ];

        public async Task<ArquivoExportado> HandleAsync(ExportarDespesasQuery query, CancellationToken cancellationToken = default)
        {
            var filtro = GetAllDespesasHandler.Filtro(query.Filtro)
                with { Pagina = 1, TamanhoPagina = RegrasDeExportacao.LimiteDeLinhas };

            var (itens, total) = await repository.ConsultarAsync(currentUser.EmpresaId, filtro);
            var linhas = itens.Select(d => d.ToResponse()).ToList();

            RegrasDeExportacao.ExigirDentroDoLimite(total);

            LogExportadas(logger, linhas.Count, null);

            return new ArquivoExportado(RegrasDeExportacao.NomeDoArquivo("despesas"),
                gerador.Gerar("Despesas", Colunas, linhas));
        }

        private static readonly Action<ILogger, int, Exception?> LogExportadas =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Exportação de despesas com {Quantidade} linhas");
    }
}
