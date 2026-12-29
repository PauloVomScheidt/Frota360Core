using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Veiculo.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Veiculos;
using Frota360.Domain.Common;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Veiculos.Commands.UpdateVeiculo
{
    public sealed class UpdateVeiculoHandler(IVeiculoRepository repository,
                                             ICategoriaVeiculoRepository categoriaRepository,
                                             IRotaRepository rotaRepository,
                                             ICurrentUserService currentUser,
                                             IAuditoriaService auditoria,
                                             ILogger<UpdateVeiculoHandler> logger)
        : ICommandHandler<UpdateVeiculoCommand, VeiculoResponse?>
    {
        public async Task<VeiculoResponse?> HandleAsync(UpdateVeiculoCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                LogIniciandoAtualizacaoDoVeiculoId(logger, command.Id);

                var veiculo = await repository.GetByIdAsync(command.Id, currentUser.EmpresaId);

                if (veiculo is null)
                {
                    LogTentativaDeAtualizarVeiculoInexistente(logger, command.Id);
                    return null;
                }

                var request = command.Data;

                // RN09 — normaliza antes de comparar: sem isso, reenviar a mesma placa em
                // caixa diferente entraria no diff como se fosse alteração.
                var placa = request.Placa.Trim().ToUpperInvariant();

                if (await repository.ExistePlacaAsync(currentUser.EmpresaId, placa, ignorarId: veiculo.Id))
                    throw new InvalidOperationException(VeiculoMappings.MensagemPlacaDuplicada(placa));

                if (veiculo.Ativo && !request.Ativo
                    && await rotaRepository.ExisteRotaAtivaComVeiculoAsync(currentUser.EmpresaId, veiculo.Id))
                    throw new InvalidOperationException("Este veículo está em rota. Encerre a rota antes de inativá-lo.");

                var categoria = await CategoriaDoVeiculo.ResolverAsync(
                    categoriaRepository, currentUser.EmpresaId, request.CategoriaVeiculoId, veiculo.CategoriaVeiculoId);

                var categoriaAnterior = veiculo.CategoriaVeiculoId is int anteriorId
                    ? await categoriaRepository.GetByIdAsync(anteriorId, currentUser.EmpresaId)
                    : null;

                // O diff é montado antes de a entidade ser mutada — depois disso o "antes" se perde.
                var alteracoes = new AlteracoesBuilder()
                    .Comparar("Nome", veiculo.NomeVeiculo, request.NomeVeiculo)
                    .Comparar("Marca", veiculo.MarcaVeiculo, request.MarcaVeiculo)
                    .Comparar("Placa", veiculo.Placa, placa)
                    .Comparar("Ano", veiculo.Ano, request.Ano)
                    .Comparar("Quilometragem", veiculo.Quilometragem, request.Quilometragem)
                    .Comparar("Último motorista", veiculo.UltimoMotorista, request.UltimoMotorista)
                    .Comparar("Data da última viagem", veiculo.DataUltimaViagem, request.DataUltimaViagem)
                    .Comparar("Capacidade do tanque", veiculo.CapacidadeTanque, request.CapacidadeTanque)
                    .Comparar("Categoria", categoriaAnterior?.Nome, categoria?.Nome)
                    .Comparar("Ativo", veiculo.Ativo, request.Ativo)
                    .Construir();

                veiculo.NomeVeiculo = request.NomeVeiculo;
                veiculo.MarcaVeiculo = request.MarcaVeiculo;
                veiculo.Placa = placa;
                veiculo.Ano = request.Ano;
                veiculo.Quilometragem = request.Quilometragem;
                veiculo.UltimoMotorista = request.UltimoMotorista;
                veiculo.DataUltimaViagem = request.DataUltimaViagem;
                veiculo.CapacidadeTanque = request.CapacidadeTanque;
                veiculo.CategoriaVeiculoId = categoria?.Id;
                veiculo.Ativo = request.Ativo;

                var atualizado = await repository.UpdateAsync(veiculo);

                LogVeiculoAtualizadoComSucesso(logger, atualizado.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.Veiculo, AcoesAuditoria.Atualizou, atualizado.Id,
                    $"Atualizou o veículo {atualizado.Placa}", alteracoes);

                // Editar a ficha não tira o carro da estrada: a resposta precisa refletir isso.
                var emRota = await rotaRepository.ExisteRotaAtivaComVeiculoAsync(currentUser.EmpresaId, atualizado.Id);

                return atualizado.ToResponse(emRota, categoria?.Nome);
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoAtualizarVeiculoId(logger, ex, command.Id);
                throw;
            }
        }

        private static readonly Action<ILogger, int, Exception?> _logIniciandoAtualizacaoDoVeiculoId =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Iniciando atualização do veículo Id {Id}");
        private static void LogIniciandoAtualizacaoDoVeiculoId(ILogger logger, int id) => _logIniciandoAtualizacaoDoVeiculoId(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logTentativaDeAtualizarVeiculoInexistente =
            LoggerMessage.Define<int>(LogLevel.Warning, default, "Tentativa de atualizar veículo inexistente. Id {Id}");
        private static void LogTentativaDeAtualizarVeiculoInexistente(ILogger logger, int id) => _logTentativaDeAtualizarVeiculoInexistente(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logVeiculoAtualizadoComSucesso =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Veículo atualizado com sucesso. Id {Id}");
        private static void LogVeiculoAtualizadoComSucesso(ILogger logger, int id) => _logVeiculoAtualizadoComSucesso(logger, id, null);

        private static readonly Action<ILogger, int, Exception?> _logErroAoAtualizarVeiculoId =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao atualizar veículo Id {Id}");
        private static void LogErroAoAtualizarVeiculoId(ILogger logger, Exception ex, int id) => _logErroAoAtualizarVeiculoId(logger, id, ex);
    }
}
