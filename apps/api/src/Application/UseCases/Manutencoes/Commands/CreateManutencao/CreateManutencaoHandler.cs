using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Veiculos;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Manutencoes.Commands.CreateManutencao
{
    public sealed class CreateManutencaoHandler(IManutencaoRepository repository,
                                                IVeiculoRepository veiculoRepository,
                                                ITipoManutencaoRepository tipoRepository,
                                                ICurrentUserService currentUser,
                                                IAuditoriaService auditoria,
                                                ILogger<CreateManutencaoHandler> logger)
        : ICommandHandler<CreateManutencaoCommand, ManutencaoResponse>
    {
        public async Task<ManutencaoResponse> HandleAsync(CreateManutencaoCommand command, CancellationToken cancellationToken = default)
        {
            var request = command.Data;

            try
            {
                LogIniciandoCadastroDeManutencaoDoTipoPara(logger, request.TipoManutencaoId, request.VeiculoId);

                // Buscas escopadas pela empresa do usuário: garantem que os ids vindos do corpo
                // não alcancem veículos ou tipos de outra empresa.
                var veiculo = await veiculoRepository.GetByIdAsync(request.VeiculoId, currentUser.EmpresaId)
                    ?? throw new InvalidOperationException($"Veículo {request.VeiculoId} não encontrado.");

                RegrasDeVeiculo.ExigirAtivo(veiculo);

                var tipo = await tipoRepository.GetByIdAsync(request.TipoManutencaoId, currentUser.EmpresaId)
                    ?? throw new InvalidOperationException($"Tipo de manutenção {request.TipoManutencaoId} não encontrado.");

                if (!tipo.Ativo)
                    throw new InvalidOperationException($"O tipo de manutenção \"{tipo.Nome}\" está inativo.");

                VencimentoDaManutencao.Exigir(tipo, request.QuilometragemPrevista, request.DataPrevista);

                if (await repository.ExisteDuplicadaAsync(currentUser.EmpresaId, request.VeiculoId,
                        request.TipoManutencaoId, request.QuilometragemPrevista))
                    throw new InvalidOperationException(VencimentoDaManutencao.MensagemDeDuplicada(tipo, request.QuilometragemPrevista));

                var manutencao = new Manutencao
                {
                    EmpresaId = currentUser.EmpresaId,
                    VeiculoId = veiculo.Id,
                    TipoManutencaoId = tipo.Id,
                    QuilometragemPrevista = request.QuilometragemPrevista,
                    DataPrevista = request.DataPrevista,
                    Status = StatusManutencao.Pendente,
                    Observacao = request.Observacao,
                    DataInclusao = DateTime.Now
                };

                var criada = await repository.AddAsync(manutencao);

                // Navegações que o mapper usa (km restantes, nome do tipo) já estão em mãos.
                criada.Veiculo = veiculo;
                criada.Tipo = tipo;

                LogManutencaoCadastradaComSucesso(logger, criada.Id, criada.VeiculoId, criada.QuilometragemPrevista);

                await auditoria.RegistrarAsync(EntidadesAuditadas.Manutencao, AcoesAuditoria.Criou, criada.Id,
                    $"Agendou {tipo.Nome} para o veículo {veiculo.Placa} {VencimentoDaManutencao.Descrever(criada)}");

                return criada.ToResponse();
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoCadastrarManutencaoDoTipoPara(logger, ex, request.TipoManutencaoId, request.VeiculoId);
                throw;
            }
        }

        private static readonly Action<ILogger, int, int, Exception?> _logIniciandoCadastroDeManutencaoDoTipoPara =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Iniciando cadastro de manutenção do tipo {TipoId} para o veículo {VeiculoId}");
        private static void LogIniciandoCadastroDeManutencaoDoTipoPara(ILogger logger, int tipoId, int veiculoId) => _logIniciandoCadastroDeManutencaoDoTipoPara(logger, tipoId, veiculoId, null);

        private static readonly Action<ILogger, int, int, int?, Exception?> _logManutencaoCadastradaComSucesso =
            LoggerMessage.Define<int, int, int?>(LogLevel.Information, default, "Manutenção cadastrada com sucesso. Id {Id} | Veículo {VeiculoId} | Previsto {Km} km");
        private static void LogManutencaoCadastradaComSucesso(ILogger logger, int id, int veiculoId, int? km) => _logManutencaoCadastradaComSucesso(logger, id, veiculoId, km, null);

        private static readonly Action<ILogger, int, int, Exception?> _logErroAoCadastrarManutencaoDoTipoPara =
            LoggerMessage.Define<int, int>(LogLevel.Error, default, "Erro ao cadastrar manutenção do tipo {TipoId} para o veículo {VeiculoId}");
        private static void LogErroAoCadastrarManutencaoDoTipoPara(ILogger logger, Exception ex, int tipoId, int veiculoId) => _logErroAoCadastrarManutencaoDoTipoPara(logger, tipoId, veiculoId, ex);
    }
}
