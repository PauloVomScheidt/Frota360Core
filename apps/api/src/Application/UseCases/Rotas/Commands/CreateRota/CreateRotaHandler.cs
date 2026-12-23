using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Rota.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Rotas;
using Frota360.Application.UseCases.Veiculos;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Rotas.Commands.CreateRota
{
    public sealed class CreateRotaHandler(IRotaRepository repository,
                                          IUsuarioRepository usuarioRepository,
                                          IVeiculoRepository veiculoRepository,
                                          ICurrentUserService currentUser,
                                          IAuditoriaService auditoria,
                                          ILogger<CreateRotaHandler> logger)
        : ICommandHandler<CreateRotaCommand, RotaResponse>
    {
        public async Task<RotaResponse> HandleAsync(CreateRotaCommand command, CancellationToken cancellationToken = default)
        {
            var request = command.Data;

            try
            {
                LogIniciandoCadastroDaRota(logger, request.EnderecoPartida, request.EnderecoChegada);

                // Motorista abre rota só para si: o id é o do próprio login e o do corpo
                // é ignorado, então nem um cliente adulterado lança rota no nome de outro.
                var codigoMotorista = currentUser.EhMotorista()
                    ? currentUser.UsuarioId
                    : request.CodigoMotorista;

                // Buscas escopadas pela empresa do usuário: garantem que os ids vindos do corpo
                // não alcancem usuários ou veículos de outra empresa. Quem não tem a role
                // Motorista também "não existe" aqui — rota só é atribuível a motorista.
                var motorista = await usuarioRepository.GetMotoristaByIdAsync(codigoMotorista, currentUser.EmpresaId)
                    ?? throw new InvalidOperationException($"Motorista {codigoMotorista} não encontrado.");

                var veiculo = await veiculoRepository.GetByIdAsync(request.CodigoVeiculo, currentUser.EmpresaId)
                    ?? throw new InvalidOperationException($"Veículo {request.CodigoVeiculo} não encontrado.");

                RegrasDeVeiculo.ExigirAtivo(veiculo);

                await RegrasDeRota.ExigirVeiculoEMotoristaLivresAsync(
                    repository, currentUser.EmpresaId, veiculo.Id, motorista.Id);

                if (request.KmInicial < veiculo.Quilometragem)
                    throw new InvalidOperationException(
                        $"A quilometragem inicial não pode ser menor que o odômetro atual do veículo ({veiculo.Quilometragem} km).");

                // Veículo rodou fora do sistema: o número mais recente vence.
                // O anterior é guardado para o diff da auditoria — é justamente o caso em que
                // hoje ninguém sabe quem fez o odômetro saltar.
                int? odometroAnterior = null;

                if (request.KmInicial > veiculo.Quilometragem)
                {
                    odometroAnterior = veiculo.Quilometragem;
                    veiculo.Quilometragem = request.KmInicial;
                    await veiculoRepository.UpdateAsync(veiculo);

                    LogQuilometragemDoVeiculoAtualizadaDeParaPela(logger, veiculo.Id, odometroAnterior, request.KmInicial);
                }

                var rota = new Rota
                {
                    EmpresaId = currentUser.EmpresaId,
                    EnderecoPartida = request.EnderecoPartida,
                    EnderecoChegada = request.EnderecoChegada,
                    LatitudePartida = request.LatitudePartida ?? 0,
                    LongitudePartida = request.LongitudePartida ?? 0,
                    LatitudeChegada = request.LatitudeChegada ?? 0,
                    LongitudeChegada = request.LongitudeChegada ?? 0,
                    DistanciaMetros = request.DistanciaMetros ?? 0,
                    DuracaoEstimadaSegundos = request.DuracaoEstimadaSegundos ?? 0,
                    PolylineCodificada = request.PolylineCodificada,
                    // O carimbo é do servidor, e só existe quando a distância veio junto:
                    // é ele que distingue "sem traçado" de "trajeto de 0 m".
                    DataCalculoRota = request.DistanciaMetros is null ? null : DateTime.Now,
                    CodigoMotorista = motorista.Id,
                    CodigoVeiculo = veiculo.Id,
                    Ativo = true,
                    DataInicio = request.DataInicio,
                    DataFim = null,
                    KmInicial = request.KmInicial,
                    DataInclusao = DateTime.Now,
                };

                var criado = await repository.AddAsync(rota);

                LogRotaCadastradaComSucesso(logger, criado.Id, criado.EnderecoPartida, criado.EnderecoChegada);

                // Criação não tem diff, mas o salto de odômetro tem — e é a informação
                // mais consequente da abertura.
                var alteracoes = new AlteracoesBuilder()
                    .Comparar($"Odômetro do veículo {veiculo.Placa}", odometroAnterior, odometroAnterior is null ? null : criado.KmInicial)
                    .Construir();

                await auditoria.RegistrarAsync(EntidadesAuditadas.Rota, AcoesAuditoria.Criou, criado.Id,
                    $"Abriu a rota {criado.EnderecoPartida} → {criado.EnderecoChegada} para {motorista.Nome}, veículo {veiculo.Placa}",
                    alteracoes);

                var resposta = criado.ToResponse();
                // A navegação não vem carregada numa entidade recém-inserida, e o nome
                // já está em mãos — não vale uma ida a mais ao banco.
                resposta.NomeMotorista = motorista.Nome;
                return resposta;
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoCadastrarRota(logger, ex, request.EnderecoPartida, request.EnderecoChegada);
                throw;
            }
        }

        private static readonly Action<ILogger, string, string, Exception?> _logIniciandoCadastroDaRota =
            LoggerMessage.Define<string, string>(LogLevel.Information, default, "Iniciando cadastro da rota {Partida} -> {Chegada}");
        private static void LogIniciandoCadastroDaRota(ILogger logger, string partida, string chegada) => _logIniciandoCadastroDaRota(logger, partida, chegada, null);

        private static readonly Action<ILogger, int, int?, int, Exception?> _logQuilometragemDoVeiculoAtualizadaDeParaPela =
            LoggerMessage.Define<int, int?, int>(LogLevel.Information, default, "Quilometragem do veículo {VeiculoId} atualizada de {Anterior} para {Atual} pela abertura da rota");
        private static void LogQuilometragemDoVeiculoAtualizadaDeParaPela(ILogger logger, int veiculoId, int? anterior, int atual) => _logQuilometragemDoVeiculoAtualizadaDeParaPela(logger, veiculoId, anterior, atual, null);

        private static readonly Action<ILogger, int, string, string, Exception?> _logRotaCadastradaComSucesso =
            LoggerMessage.Define<int, string, string>(LogLevel.Information, default, "Rota cadastrada com sucesso. Id {Id} | Partida {Partida} | Chegada {Chegada}");
        private static void LogRotaCadastradaComSucesso(ILogger logger, int id, string partida, string chegada) => _logRotaCadastradaComSucesso(logger, id, partida, chegada, null);

        private static readonly Action<ILogger, string, string, Exception?> _logErroAoCadastrarRota =
            LoggerMessage.Define<string, string>(LogLevel.Error, default, "Erro ao cadastrar rota {Partida} -> {Chegada}");
        private static void LogErroAoCadastrarRota(ILogger logger, Exception ex, string partida, string chegada) => _logErroAoCadastrarRota(logger, partida, chegada, ex);
    }
}
