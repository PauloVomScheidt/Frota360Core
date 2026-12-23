using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Documento.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Documentos.Commands.CreateDocumento
{
    public sealed class CreateDocumentoHandler(IDocumentoRepository repository,
                                               IVeiculoRepository veiculoRepository,
                                               IUsuarioRepository usuarioRepository,
                                               ICurrentUserService currentUser,
                                               IAuditoriaService auditoria,
                                               ILogger<CreateDocumentoHandler> logger)
        : ICommandHandler<CreateDocumentoCommand, DocumentoResponse>
    {
        public async Task<DocumentoResponse> HandleAsync(CreateDocumentoCommand command, CancellationToken cancellationToken = default)
        {
            var request = command.Data;

            try
            {
                LogIniciando(logger);

                var tipo = Enum.Parse<TipoDocumento>(request.Tipo);
                var descricao = DescricaoDoDocumento.Exigir(tipo, request.Descricao);
                var veiculo = await ResolverVeiculoAsync(request.VeiculoId);
                var motorista = await ResolverMotoristaAsync(request.MotoristaId);

                if (tipo is TipoDocumento.Licenciamento or TipoDocumento.Cnh
                    && await repository.ExisteDoTipoAsync(currentUser.EmpresaId, tipo, veiculo?.Id, motorista?.Id))
                    throw new InvalidOperationException(tipo == TipoDocumento.Cnh
                        ? "Este motorista já tem a CNH cadastrada. Para renovar, troque a data no documento existente."
                        : "Este veículo já tem o licenciamento cadastrado. Para renovar, troque a data no documento existente.");

                var criado = await repository.AddAsync(new Documento
                {
                    EmpresaId = currentUser.EmpresaId,
                    Tipo = tipo,
                    VeiculoId = veiculo?.Id,
                    MotoristaId = motorista?.Id,
                    Descricao = descricao,
                    DataVencimento = request.DataVencimento.Date,
                    DataInclusao = DateTime.Now
                });

                criado.Veiculo = veiculo;
                criado.Motorista = motorista;

                LogCadastrado(logger, criado.Id);

                await auditoria.RegistrarAsync(EntidadesAuditadas.Documento, AcoesAuditoria.Criou, criado.Id,
                    $"Cadastrou o documento {criado.Identificar()}, com vencimento em {criado.DataVencimento:dd/MM/yyyy}");

                return criado.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErro(logger, ex);
                throw;
            }
        }

        private async Task<Veiculo?> ResolverVeiculoAsync(int? veiculoId)
        {
            if (veiculoId is not int id)
                return null;

            return await veiculoRepository.GetByIdAsync(id, currentUser.EmpresaId)
                ?? throw new InvalidOperationException($"Veículo {id} não encontrado.");
        }

        private async Task<Usuario?> ResolverMotoristaAsync(int? motoristaId)
        {
            if (motoristaId is not int id)
                return null;

            return await usuarioRepository.GetMotoristaByIdAsync(id, currentUser.EmpresaId)
                ?? throw new InvalidOperationException($"Motorista {id} não encontrado.");
        }

        private static readonly Action<ILogger, Exception?> _logIniciando =
            LoggerMessage.Define(LogLevel.Information, default, "Iniciando cadastro de documento");
        private static void LogIniciando(ILogger logger) => _logIniciando(logger, null);

        private static readonly Action<ILogger, int, Exception?> _logCadastrado =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Documento cadastrado com sucesso. Id {Id}");
        private static void LogCadastrado(ILogger logger, int id) => _logCadastrado(logger, id, null);

        private static readonly Action<ILogger, Exception?> _logErro =
            LoggerMessage.Define(LogLevel.Error, default, "Erro ao cadastrar documento");
        private static void LogErro(ILogger logger, Exception ex) => _logErro(logger, ex);
    }
}
