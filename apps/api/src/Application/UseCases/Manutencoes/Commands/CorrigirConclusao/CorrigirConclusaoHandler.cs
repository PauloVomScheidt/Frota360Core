using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Manutencoes.Commands.CorrigirConclusao
{
    public sealed class CorrigirConclusaoHandler(IManutencaoRepository repository,
                                                 IVeiculoRepository veiculoRepository,
                                                 ICurrentUserService currentUser,
                                                 IAuditoriaService auditoria,
                                                 ILogger<CorrigirConclusaoHandler> logger)
        : ICommandHandler<CorrigirConclusaoCommand, ManutencaoResponse?>
    {
        public async Task<ManutencaoResponse?> HandleAsync(CorrigirConclusaoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoCorrecao(logger, command.Id);

                var manutencao = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (manutencao is null)
                {
                    LogManutencaoInexistente(logger, command.Id);
                    return null;
                }

                if (manutencao.Status != StatusManutencao.Realizada)
                    throw new InvalidOperationException("Só é possível corrigir uma manutenção concluída.");

                var request = command.Data;

                // Ao contrário da conclusão, a observação vazia apaga a atual: o formulário já abre com ela.
                var observacao = string.IsNullOrWhiteSpace(request.Observacao) ? null : request.Observacao;

                // A tela só edita o dia: no mesmo dia, a hora gravada fica.
                var dataRealizacao = manutencao.DataRealizacao is DateTime atual && atual.Date == request.DataRealizacao.Date
                    ? atual
                    : request.DataRealizacao;

                var alteracoes = new AlteracoesBuilder()
                    .Comparar("Quilometragem realizada", manutencao.QuilometragemRealizada, request.QuilometragemRealizada)
                    .Comparar("Data de realização", manutencao.DataRealizacao, dataRealizacao)
                    .Comparar("Custo", manutencao.Custo, request.Custo)
                    .Comparar("Observação", manutencao.Observacao, observacao);

                manutencao.QuilometragemRealizada = request.QuilometragemRealizada;
                manutencao.DataRealizacao = dataRealizacao;
                manutencao.Custo = request.Custo;
                manutencao.Observacao = observacao;

                var corrigida = await repository.UpdateAsync(manutencao);

                var (placa, odometroAnterior) = await OdometroPelaManutencao.AvancarAsync(
                    veiculoRepository, currentUser.EmpresaId, corrigida.VeiculoId, request.QuilometragemRealizada);

                if (odometroAnterior is not null)
                    alteracoes.Comparar($"Odômetro do veículo {placa}", odometroAnterior, request.QuilometragemRealizada);

                LogConclusaoCorrigida(logger, corrigida.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Atualizou, corrigida.Id,
                    $"Corrigiu a conclusão da manutenção #{corrigida.Id} ({corrigida.Tipo?.Nome}, veículo {placa})",
                    alteracoes.Construir());

                return corrigida.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoCorrigir(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoCorrecao =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando correção da conclusão da manutenção Id {Id}");
        private static void LogIniciandoCorrecao(ILogger logger, int id) => _logIniciandoCorrecao(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logManutencaoInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de corrigir a conclusão de manutenção inexistente. Id {Id}");
        private static void LogManutencaoInexistente(ILogger logger, int id) => _logManutencaoInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logConclusaoCorrigida =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Conclusão da manutenção corrigida com sucesso. Id {Id}");
        private static void LogConclusaoCorrigida(ILogger logger, int id) => _logConclusaoCorrigida(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoCorrigir =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao corrigir a conclusão da manutenção Id {Id}");
        private static void LogErroAoCorrigir(ILogger logger, Exception ex, int id) => _logErroAoCorrigir(logger, id, ex);
    }
}
