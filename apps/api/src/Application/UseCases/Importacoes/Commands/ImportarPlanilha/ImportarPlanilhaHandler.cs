using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.DTOs.Importacao.Response;
using Frota360.Application.Interfaces;
using Frota360.Application.UseCases.Manutencoes;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.UseCases.Importacoes.Commands.ImportarPlanilha
{
    /// <summary>
    /// RN30: veículos e manutenções entram juntos ou não entram. Os convites saem depois, um a um,
    /// porque um e-mail já enviado não tem como ser desfeito.
    /// </summary>
    public sealed class ImportarPlanilhaHandler(AnalisadorDaImportacao analisador,
                                                IManutencaoRepository manutencaoRepository,
                                                IVeiculoRepository veiculoRepository,
                                                IConviteService conviteService,
                                                ICurrentUserService currentUser,
                                                IAuditoriaService auditoria,
                                                ILogger<ImportarPlanilhaHandler> logger)
        : ICommandHandler<ImportarPlanilhaCommand, ImportacaoConcluidaResponse>
    {
        private const int FalhasSeguidasAteParar = 3;

        private sealed record Avanco(Veiculo Veiculo, int De, int Para);

        public async Task<ImportacaoConcluidaResponse> HandleAsync(ImportarPlanilhaCommand command, CancellationToken cancellationToken = default)
        {
            try
            {
                var analise = await analisador.AnalisarAsync(command.Data.Arquivo);

                if (analise.ComErro > 0)
                    throw new InvalidOperationException("A planilha tem linhas com erro, e nada foi gravado. Confira de novo e corrija as linhas.");
                if (!analise.TemNovidade)
                    throw new InvalidOperationException("A planilha não tem nada novo para importar.");

                if (analise.Veiculos.Count + analise.Manutencoes.Count > 0)
                    await GravarAsync(analise);

                var response = new ImportacaoConcluidaResponse
                {
                    Veiculos = analise.Veiculos.Count,
                    Manutencoes = analise.Manutencoes.Count
                };
                await ConvidarAsync(analise.Motoristas, response);

                LogImportada(logger, response.Veiculos, response.Manutencoes, response.ConvitesEnviados, null);
                return response;
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                LogErroAoImportar(logger, ex);
                throw;
            }
        }

        private async Task GravarAsync(AnaliseDaImportacao analise)
        {
            var avancos = await AvancarOdometrosAsync(analise.Manutencoes);
            await manutencaoRepository.GravarImportacaoAsync(analise.Veiculos, [.. analise.Manutencoes.Select(m => m.Manutencao)]);

            await auditoria.RegistrarVariosAsync(
            [
                .. analise.Veiculos.Select(v => new RegistroDeAuditoria(EntidadesAuditadas.Veiculo, AcoesAuditoria.Criou, v.Id,
                    $"Cadastrou o veículo {v.Placa} ({v.MarcaVeiculo} {v.NomeVeiculo}), por planilha")),
                .. analise.Manutencoes.Select(m => new RegistroDeAuditoria(EntidadesAuditadas.Manutencao, AcoesAuditoria.Criou, m.Manutencao.Id, Descrever(m))),
                .. avancos.Select(a => new RegistroDeAuditoria(EntidadesAuditadas.Veiculo, AcoesAuditoria.Atualizou, a.Veiculo.Id,
                    $"Avançou o odômetro do veículo {a.Veiculo.Placa} ao importar manutenções por planilha",
                    new AlteracoesBuilder().Comparar("Quilometragem", a.De, a.Para).Construir()))
            ]);
        }

        private async Task<List<Avanco>> AvancarOdometrosAsync(List<ManutencaoDaImportacao> manutencoes)
        {
            var maiores = manutencoes
                .Where(m => m.Manutencao.QuilometragemRealizada > m.Veiculo.Quilometragem)
                .GroupBy(m => m.Veiculo)
                .ToDictionary(g => g.Key, g => g.Max(m => m.Manutencao.QuilometragemRealizada!.Value));

            foreach (var (novo, quilometragem) in maiores.Where(m => m.Key.Id == 0))
                novo.Quilometragem = quilometragem;

            var cadastrados = maiores.Where(m => m.Key.Id > 0).ToDictionary(m => m.Key.Id, m => m.Value);
            if (cadastrados.Count == 0)
                return [];

            var avancos = new List<Avanco>();
            foreach (var veiculo in await veiculoRepository.ListarPorIdsAsync(currentUser.EmpresaId, cadastrados.Keys))
            {
                if (cadastrados[veiculo.Id] <= veiculo.Quilometragem)
                    continue;

                avancos.Add(new Avanco(veiculo, veiculo.Quilometragem, cadastrados[veiculo.Id]));
                veiculo.Quilometragem = cadastrados[veiculo.Id];
            }

            return avancos;
        }

        private static string Descrever(ManutencaoDaImportacao m)
            => m.Manutencao.Status == StatusManutencao.Realizada
                ? $"Registrou {m.Tipo.Nome} já realizada no veículo {m.Veiculo.Placa} aos {m.Manutencao.QuilometragemRealizada} km, por planilha"
                : $"Agendou {m.Tipo.Nome} para o veículo {m.Veiculo.Placa} {VencimentoDaManutencao.Descrever(m.Manutencao)}, por planilha";

        private async Task ConvidarAsync(List<MotoristaDaImportacao> motoristas, ImportacaoConcluidaResponse response)
        {
            var falhasSeguidas = 0;

            foreach (var motorista in motoristas)
            {
                var motivo = falhasSeguidas >= FalhasSeguidasAteParar
                    ? "O envio de e-mails está falhando. Importe a planilha de novo mais tarde."
                    : await ConvidarAsync(motorista);

                if (motivo is null)
                {
                    falhasSeguidas = 0;
                    response.ConvitesEnviados++;
                    continue;
                }

                falhasSeguidas++;
                response.ConvitesNaoEnviados.Add(new ConviteNaoEnviadoResponse { Linha = motorista.Linha, Email = motorista.Email, Motivo = motivo });
            }
        }

        // Os veículos já foram gravados: falha de um convite vira resultado, nunca erro da importação.
        private async Task<string?> ConvidarAsync(MotoristaDaImportacao motorista)
        {
            try
            {
                await conviteService.CriarParaEmpresaAsync(
                    currentUser.EmpresaId, currentUser.UsuarioId, motorista.Email, Roles.Motorista, motorista.Nome);
                return null;
            }
            catch (InvalidOperationException ex) when (ex.InnerException is null)
            {
                return ex.Message;
            }
            catch (Exception ex)
            {
                LogErroNoConvite(logger, motorista.Linha, ex);
                return "Não foi possível enviar o convite. Tente novamente mais tarde.";
            }
        }

        private static readonly Action<ILogger, int, int, int, Exception?> LogImportada =
            LoggerMessage.Define<int, int, int>(LogLevel.Information, default,
                "Planilha importada. Veículos {Veiculos} | Manutenções {Manutencoes} | Convites {Convites}");

        private static readonly Action<ILogger, Exception?> LogErroAoImportar =
            LoggerMessage.Define(LogLevel.Error, default, "Erro ao importar planilha");

        private static readonly Action<ILogger, int, Exception?> LogErroNoConvite =
            LoggerMessage.Define<int>(LogLevel.Error, default, "Erro ao convidar o motorista da linha {Linha} da planilha");
    }
}
