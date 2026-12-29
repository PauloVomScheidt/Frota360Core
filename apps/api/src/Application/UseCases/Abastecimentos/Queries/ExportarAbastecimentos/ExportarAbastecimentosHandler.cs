using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Exportacao;
using Frota360.Application.DTOs.Abastecimento.Response;
using Frota360.Application.UseCases.Abastecimentos.Queries.GetAllAbastecimentos;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Abastecimentos.Queries.ExportarAbastecimentos
{
    public sealed class ExportarAbastecimentosHandler(IAbastecimentoRepository repository,
        IGeradorDePlanilha gerador,
        ICurrentUserService currentUser,
        ILogger<ExportarAbastecimentosHandler> logger)
        : IQueryHandler<ExportarAbastecimentosQuery, ArquivoExportado>
    {
        private static readonly ColunaPlanilha<AbastecimentoResponse>[] Colunas =
        [
            new("Data", FormatoDeCelula.Data, x => x.DataAbastecimento, 12),
            new("Placa", FormatoDeCelula.Texto, x => x.VeiculoPlaca, 11),
            new("Veículo", FormatoDeCelula.Texto, x => x.VeiculoNome, 26),
            new("Motorista", FormatoDeCelula.Texto, x => x.MotoristaNome, 26),
            new("Combustível", FormatoDeCelula.Texto, x => x.TipoCombustivelNome, 18),
            new("Posto", FormatoDeCelula.Texto, x => x.PostoNome, 26),
            new("Litros", FormatoDeCelula.Decimal, x => x.Litros, 11),
            new("Valor do litro (R$)", FormatoDeCelula.Decimal, x => x.ValorLitro, 18),
            new("Valor total", FormatoDeCelula.Moeda, x => x.Valor, 15),
            new("Odômetro (km)", FormatoDeCelula.Inteiro, x => x.Odometro, 15),
            new("Nota fiscal", FormatoDeCelula.Texto, x => x.NotaFiscal, 18),
            new("Frentista", FormatoDeCelula.Texto, x => x.Frentista, 20),
            new("Quem lançou", FormatoDeCelula.Texto, x => x.UsuarioNome, 26),
            new("Observação", FormatoDeCelula.Texto, x => x.Observacao, 50)
        ];

        public async Task<ArquivoExportado> HandleAsync(ExportarAbastecimentosQuery query, CancellationToken cancellationToken = default)
        {
            var filtro = (await GetAllAbastecimentosHandler.FiltroDoUsuarioAsync(query.Filtro, currentUser, repository))
                with { Pagina = 1, TamanhoPagina = RegrasDeExportacao.LimiteDeLinhas };

            var (itens, total) = await repository.ConsultarAsync(currentUser.EmpresaId, filtro);
            var linhas = itens.Select(a => a.ToResponse()).ToList();

            RegrasDeExportacao.ExigirDentroDoLimite(total);

            LogExportadas(logger, linhas.Count, null);

            return new ArquivoExportado(RegrasDeExportacao.NomeDoArquivo("abastecimentos"),
                gerador.Gerar("Abastecimentos", Colunas, linhas));
        }

        private static readonly Action<ILogger, int, Exception?> LogExportadas =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Exportação de abastecimentos com {Quantidade} linhas");
    }
}
