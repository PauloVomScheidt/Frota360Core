using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Exportacao;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;
using Frota360.Domain.ReadModels;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Custos.Queries.ExportarCustos
{
    public sealed class ExportarCustosHandler(ICustoRepository repository,
        IGeradorDePlanilha gerador,
        ICurrentUserService currentUser,
        ILogger<ExportarCustosHandler> logger)
        : IQueryHandler<ExportarCustosQuery, ArquivoExportado>
    {
        private static readonly ColunaPlanilha<LancamentoCusto>[] Colunas =
        [
            new("Data", FormatoDeCelula.Data, x => x.Data, 12),
            new("Origem", FormatoDeCelula.Texto, x => NomeDaOrigem(x.Origem), 15),
            new("Categoria", FormatoDeCelula.Texto, x => x.Categoria, 26),
            new("Placa", FormatoDeCelula.Texto, x => x.VeiculoPlaca, 11),
            new("Veículo", FormatoDeCelula.Texto, x => x.VeiculoNome, 26),
            new("Motorista", FormatoDeCelula.Texto, x => x.MotoristaNome, 26),
            new("Valor", FormatoDeCelula.Moeda, x => x.Valor, 15),
            new("Observação", FormatoDeCelula.Texto, x => x.Observacao, 50)
        ];

        public async Task<ArquivoExportado> HandleAsync(ExportarCustosQuery query, CancellationToken cancellationToken = default)
        {
            var (linhas, total) = await repository.ConsultarAsync(
                currentUser.EmpresaId, query.Filtro.ParaFiltro(), pagina: 1, RegrasDeExportacao.LimiteDeLinhas);

            RegrasDeExportacao.ExigirDentroDoLimite(total);

            LogExportadas(logger, linhas.Count, null);

            return new ArquivoExportado(RegrasDeExportacao.NomeDoArquivo("custos"),
                gerador.Gerar("Custos", Colunas, linhas));
        }

        private static string NomeDaOrigem(OrigemCusto origem)
            => origem == OrigemCusto.Manutencao ? "Manutenção" : origem.ToString();

        private static readonly Action<ILogger, int, Exception?> LogExportadas =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Exportação de custos com {Quantidade} linhas");
    }
}
