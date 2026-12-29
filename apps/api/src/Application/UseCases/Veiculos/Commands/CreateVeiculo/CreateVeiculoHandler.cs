using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Veiculo.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Veiculos;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Veiculos.Commands.CreateVeiculo
{
    public sealed class CreateVeiculoHandler(IVeiculoRepository repository,
                                             ICategoriaVeiculoRepository categoriaRepository,
                                             ICurrentUserService currentUser,
                                             IAuditoriaService auditoria,
                                             ILogger<CreateVeiculoHandler> logger)
        : ICommandHandler<CreateVeiculoCommand, VeiculoResponse>
    {
        public async Task<VeiculoResponse> HandleAsync(CreateVeiculoCommand command, CancellationToken cancellationToken = default)
        {
            var request = command.Data;

            try
            {
                LogIniciandoCadastroDeVeiculoComPlaca(logger, request.Placa);

                // RN09 — a placa é gravada sempre em maiúsculas; o validator aceita as duas
                // caixas para que um cliente da API não leve 422 por causa disso.
                var placa = request.Placa.Trim().ToUpperInvariant();

                if (await repository.ExistePlacaAsync(currentUser.EmpresaId, placa))
                    throw new InvalidOperationException(VeiculoMappings.MensagemPlacaDuplicada(placa));

                var categoria = await CategoriaDoVeiculo.ResolverAsync(categoriaRepository, currentUser.EmpresaId, request.CategoriaVeiculoId);

                var veiculo = new Veiculo
                {
                    EmpresaId = currentUser.EmpresaId,
                    NomeVeiculo = request.NomeVeiculo,
                    MarcaVeiculo = request.MarcaVeiculo,
                    Placa = placa,
                    Ano = request.Ano,
                    Quilometragem = request.Quilometragem,
                    UltimoMotorista = request.UltimoMotorista,
                    DataUltimaViagem = request.DataUltimaViagem,
                    CapacidadeTanque = request.CapacidadeTanque,
                    CategoriaVeiculoId = categoria?.Id,
                    DataInclusao = DateTime.Now
                };

                var criado = await repository.AddAsync(veiculo);

                LogVeiculoCadastradoComSucesso(logger, criado.Id, criado.Placa);

                await auditoria.RegistrarAsync(EntidadesAuditadas.Veiculo, AcoesAuditoria.Criou, criado.Id,
                    $"Cadastrou o veículo {criado.Placa} ({criado.MarcaVeiculo} {criado.NomeVeiculo})");

                // Veículo recém-cadastrado não tem rota: não há o que consultar.
                return criado.ToResponse(emRota: false, categoria?.Nome);
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoCadastrarVeiculoComPlaca(logger, ex, request.Placa);
                throw;
            }
        }

        private static readonly Action<ILogger, string, Exception?> _logIniciandoCadastroDeVeiculoComPlaca =
            LoggerMessage.Define<string>(LogLevel.Information, default, "Iniciando cadastro de veículo com placa {Placa}");
        private static void LogIniciandoCadastroDeVeiculoComPlaca(ILogger logger, string placa) => _logIniciandoCadastroDeVeiculoComPlaca(logger, placa, null);

        private static readonly Action<ILogger, int, string, Exception?> _logVeiculoCadastradoComSucesso =
            LoggerMessage.Define<int, string>(LogLevel.Information, default, "Veículo cadastrado com sucesso. Id: {Id} | Placa: {Placa}");
        private static void LogVeiculoCadastradoComSucesso(ILogger logger, int id, string placa) => _logVeiculoCadastradoComSucesso(logger, id, placa, null);

        private static readonly Action<ILogger, string, Exception?> _logErroAoCadastrarVeiculoComPlaca =
            LoggerMessage.Define<string>(LogLevel.Error, default, "Erro ao cadastrar veículo com placa {Placa}");
        private static void LogErroAoCadastrarVeiculoComPlaca(ILogger logger, Exception ex, string placa) => _logErroAoCadastrarVeiculoComPlaca(logger, placa, ex);
    }
}
