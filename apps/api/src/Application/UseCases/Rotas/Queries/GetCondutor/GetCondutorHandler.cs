using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Rota.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Rotas.Queries.GetCondutor
{
    public sealed class GetCondutorHandler(IRotaRepository repository,
                                           IVeiculoRepository veiculoRepository,
                                           ICurrentUserService currentUser,
                                           ILogger<GetCondutorHandler> logger)
        : IQueryHandler<GetCondutorQuery, CondutorNoMomentoResponse>
    {
        public async Task<CondutorNoMomentoResponse> HandleAsync(GetCondutorQuery query, CancellationToken cancellationToken = default)
        {
            var (veiculoId, momento) = (query.Data.VeiculoId, query.Data.Momento);
            var empresaId = currentUser.EmpresaId;

            try
            {
                LogBuscandoCondutor(logger, veiculoId, momento);

                _ = await veiculoRepository.GetByIdAsync(veiculoId, empresaId)
                    ?? throw new InvalidOperationException($"Veículo {veiculoId} não encontrado.");

                var rotas = await repository.ListarNoMomentoAsync(empresaId, veiculoId, momento);

                var situacao = rotas.Count switch
                {
                    0 => SituacaoDoCondutor.SemRegistro,
                    1 when RegrasDeRota.CobreComCerteza(rotas[0], momento) => SituacaoDoCondutor.Confirmado,
                    _ => SituacaoDoCondutor.Possivel
                };

                var resposta = new CondutorNoMomentoResponse
                {
                    Situacao = situacao.ToString(),
                    Rotas = [.. rotas.Select(r => r.ToResponse())]
                };

                if (situacao == SituacaoDoCondutor.SemRegistro)
                {
                    resposta.Anterior = (await repository.GetAnteriorAoMomentoAsync(empresaId, veiculoId, momento))?.ToResponse();
                    resposta.Seguinte = (await repository.GetSeguinteAoMomentoAsync(empresaId, veiculoId, momento))?.ToResponse();
                }

                LogCondutorConsultado(logger, veiculoId, situacao, rotas.Count);

                return resposta;
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoBuscarCondutor(logger, ex, veiculoId);
                throw;
            }
        }

        private static readonly Action<ILogger, int, DateTime, Exception?> _logBuscandoCondutor =
            LoggerMessage.Define<int, DateTime>(LogLevel.Information, default, "Buscando quem estava com o veículo {VeiculoId} em {Momento}");
        private static void LogBuscandoCondutor(ILogger logger, int veiculoId, DateTime momento) => _logBuscandoCondutor(logger, veiculoId, momento, null);

        private static readonly Action<ILogger, int, SituacaoDoCondutor, int, Exception?> _logCondutorConsultado =
            LoggerMessage.Define<int, SituacaoDoCondutor, int>(LogLevel.Information, default, "Condutor do veículo {VeiculoId}: {Situacao}, com {Quantidade} rota(s)");
        private static void LogCondutorConsultado(ILogger logger, int veiculoId, SituacaoDoCondutor situacao, int quantidade) => _logCondutorConsultado(logger, veiculoId, situacao, quantidade, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoBuscarCondutor =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao buscar o condutor do veículo {VeiculoId}");
        private static void LogErroAoBuscarCondutor(ILogger logger, Exception ex, int veiculoId) => _logErroAoBuscarCondutor(logger, veiculoId, ex);
    }
}
