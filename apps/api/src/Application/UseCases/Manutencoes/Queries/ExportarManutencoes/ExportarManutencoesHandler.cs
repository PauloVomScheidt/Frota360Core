using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Exportacao;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Manutencoes.Queries.ExportarManutencoes
{
    public sealed class ExportarManutencoesHandler(IManutencaoRepository repository,
        IGeradorDePlanilha gerador,
        ICurrentUserService currentUser,
        ILogger<ExportarManutencoesHandler> logger)
        : IQueryHandler<ExportarManutencoesQuery, ArquivoExportado>
    {
        private static readonly ColunaPlanilha<ManutencaoResponse>[] Colunas =
        [
            new("Placa", FormatoDeCelula.Texto, x => x.VeiculoPlaca, 11),
            new("Veículo", FormatoDeCelula.Texto, x => x.VeiculoNome, 26),
            new("Manutenção", FormatoDeCelula.Texto, x => x.TipoManutencaoNome, 28),
            new("Situação", FormatoDeCelula.Texto, x => NomeDaSituacao(x), 12),
            new("Km previsto", FormatoDeCelula.Inteiro, x => x.QuilometragemPrevista, 13),
            new("Prazo", FormatoDeCelula.Data, x => x.DataPrevista, 12),
            new("Km restantes", FormatoDeCelula.Inteiro, x => x.KmRestantes, 13),
            new("Concluída em", FormatoDeCelula.Data, x => x.DataRealizacao, 14),
            new("Km realizado", FormatoDeCelula.Inteiro, x => x.QuilometragemRealizada, 13),
            new("Custo", FormatoDeCelula.Moeda, x => x.Custo, 15),
            new("Observação", FormatoDeCelula.Texto, x => x.Observacao, 50)
        ];

        public async Task<ArquivoExportado> HandleAsync(ExportarManutencoesQuery query, CancellationToken cancellationToken = default)
        {
            var f = query.Filtro;
            var filtro = new FiltroManutencao(1, RegrasDeExportacao.LimiteDeLinhas, f.VeiculoId, f.Status, f.De, f.Ate);

            var (itens, total) = await repository.ConsultarAsync(currentUser.EmpresaId, filtro);

            // Pendentes na frente, da mais urgente para a menos, como na fila da tela.
            var linhas = itens.Select(m => m.ToResponse())
                .Where(m => f.Situacao is null || m.Situacao() == f.Situacao)
                .OrderBy(m => m.KmRestantes is null)
                .ThenByDescending(m => m.Atrasada)
                .ThenBy(m => m.KmRestantes)
                .ToList();

            RegrasDeExportacao.ExigirDentroDoLimite(total);

            LogExportadas(logger, linhas.Count, null);

            return new ArquivoExportado(RegrasDeExportacao.NomeDoArquivo("manutencoes"),
                gerador.Gerar("Manutenções", Colunas, linhas));
        }

        private static string NomeDaSituacao(ManutencaoResponse manutencao) => manutencao.Situacao() switch
        {
            SituacaoPendente.EmDia => "Em dia",
            SituacaoPendente situacao => situacao.ToString(),
            null => manutencao.Status == nameof(StatusManutencao.Realizada) ? "Concluída" : manutencao.Status
        };

        private static readonly Action<ILogger, int, Exception?> LogExportadas =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Exportação de manutencoes com {Quantidade} linhas");
    }
}
