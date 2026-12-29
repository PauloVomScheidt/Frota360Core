using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.CategoriaVeiculo.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.CategoriasVeiculo.Commands.CreateCategoriaVeiculo
{
    public sealed class CreateCategoriaVeiculoHandler(ICategoriaVeiculoRepository repository,
                                                 ICurrentUserService currentUser,
                                                 IAuditoriaService auditoria,
                                                 ILogger<CreateCategoriaVeiculoHandler> logger)
        : ICommandHandler<CreateCategoriaVeiculoCommand, CategoriaVeiculoResponse>
    {
        public async Task<CategoriaVeiculoResponse> HandleAsync(CreateCategoriaVeiculoCommand command, CancellationToken cancellationToken = default)
        {
            var request = command.Data;
            var nome = request.Nome.Trim();

            try
            {
                LogIniciandoCadastroDaCategoriaDeVeiculo(logger, nome);

                if (await repository.ExisteNomeAsync(currentUser.EmpresaId, nome))
                    throw new InvalidOperationException($"Já existe uma categoria de veículo chamada \"{nome}\".");

                var criada = await repository.AddAsync(new CategoriaVeiculo
                {
                    EmpresaId = currentUser.EmpresaId,
                    Nome = nome,
                    Ativo = true,
                    DataInclusao = DateTime.Now
                });

                LogCategoriaDeVeiculoCadastradaComSucesso(logger, criada.Id, criada.Nome);

                await auditoria.RegistrarAsync(EntidadesAuditadas.CategoriaVeiculo, AcoesAuditoria.Criou, criada.Id,
                    $"Criou a categoria de veículo \"{criada.Nome}\"");

                return criada.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoCadastrarCategoriaDeVeiculo(logger, ex, nome);
                throw;
            }
        }

        private static readonly Action<ILogger, string, Exception?> _logIniciandoCadastroDaCategoriaDeVeiculo =
            LoggerMessage.Define<string>(LogLevel.Information, default, "Iniciando cadastro da categoria de veículo {Nome}");
        private static void LogIniciandoCadastroDaCategoriaDeVeiculo(ILogger logger, string nome) => _logIniciandoCadastroDaCategoriaDeVeiculo(logger, nome, null);

        private static readonly Action<ILogger, int, string, Exception?> _logCategoriaDeVeiculoCadastradaComSucesso =
            LoggerMessage.Define<int, string>(LogLevel.Information, default, "Categoria de veículo cadastrada com sucesso. Id {Id} | Nome {Nome}");
        private static void LogCategoriaDeVeiculoCadastradaComSucesso(ILogger logger, int id, string nome) => _logCategoriaDeVeiculoCadastradaComSucesso(logger, id, nome, null);

        private static readonly Action<ILogger, string, Exception?> _logErroAoCadastrarCategoriaDeVeiculo =
            LoggerMessage.Define<string>(LogLevel.Error, default, "Erro ao cadastrar categoria de veículo {Nome}");
        private static void LogErroAoCadastrarCategoriaDeVeiculo(ILogger logger, Exception ex, string nome) => _logErroAoCadastrarCategoriaDeVeiculo(logger, nome, ex);
    }
}
