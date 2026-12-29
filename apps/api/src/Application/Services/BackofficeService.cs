using Frota360.Application.DTOs.Backoffice.Request;
using Frota360.Application.DTOs.Backoffice.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.Services
{
    public class BackofficeService(IEmpresaRepository empresaRepository,
                                   IConviteService conviteService,
                                   ITipoManutencaoRepository tipoManutencaoRepository,
                                   ITipoDespesaRepository tipoDespesaRepository,
                                   ITipoCombustivelRepository tipoCombustivelRepository,
                                   ICategoriaVeiculoRepository categoriaVeiculoRepository,
                                   ILogger<BackofficeService> logger) : IBackofficeService
    {
        public async Task<EmpresaProvisionadaResponse> ProvisionarEmpresaAsync(ProvisionarEmpresaRequest request)
        {
            if (!string.IsNullOrWhiteSpace(request.CNPJ) && await empresaRepository.ExisteCnpjAsync(request.CNPJ))
                throw new InvalidOperationException("CNPJ já cadastrado.");

            var empresa = await empresaRepository.AddAsync(new Empresa
            {
                Nome = request.NomeEmpresa,
                CNPJ = string.IsNullOrWhiteSpace(request.CNPJ) ? null : request.CNPJ,
                Ativo = true,
                DataInclusao = DateTime.Now
            });

            await SemearTiposManutencaoAsync(empresa.Id);
            await SemearTiposDespesaAsync(empresa.Id);
            await SemearTiposCombustivelAsync(empresa.Id);
            await SemearCategoriasVeiculoAsync(empresa.Id);

            var convite = await conviteService.CriarParaEmpresaAsync(
                empresa.Id, criadoPorUsuarioId: null, request.EmailAdmin, Roles.Admin);

            LogEmpresaProvisionada(logger, empresa.Id, empresa.Nome, request.EmailAdmin);

            return new EmpresaProvisionadaResponse
            {
                EmpresaId = empresa.Id,
                NomeEmpresa = empresa.Nome,
                EmailAdmin = request.EmailAdmin,
                LinkConvite = convite.LinkConvite
            };
        }

        /// <summary>
        /// Semeia o catálogo padrão de manutenção para que a empresa nova já tenha o que
        /// selecionar na tela; a partir daqui o catálogo é editável por ela.
        /// </summary>
        private async Task SemearTiposManutencaoAsync(int empresaId)
        {
            var agora = DateTime.Now;

            await tipoManutencaoRepository.AddRangeAsync(
                TiposManutencaoPadrao.Itens.Select(item => new TipoManutencao
                {
                    EmpresaId = empresaId,
                    Nome = item.Nome,
                    IntervaloKm = item.IntervaloKm,
                    Ativo = true,
                    DataInclusao = agora
                }));

            LogCatalogoPadraoDeManutencaoSemeadoParaA(logger, empresaId, TiposManutencaoPadrao.Itens.Count);
        }

        /// <summary>
        /// Mesmo motivo do catálogo de manutenção: sem tipo cadastrado, a tela de despesas
        /// abre com o seletor vazio e não aceita lançamento nenhum.
        /// </summary>
        private async Task SemearTiposDespesaAsync(int empresaId)
        {
            var agora = DateTime.Now;

            await tipoDespesaRepository.AddRangeAsync(
                TiposDespesaPadrao.Itens.Select(item => new TipoDespesa
                {
                    EmpresaId = empresaId,
                    Nome = item.Nome,
                    Ativo = true,
                    ExigeMotorista = item.ExigeMotorista,
                    DataInclusao = agora
                }));

            LogCatalogoPadraoDeDespesaSemeadoParaA(logger, empresaId, TiposDespesaPadrao.Itens.Count);
        }

        /// <summary>
        /// Mesmo motivo dos outros dois: sem combustível cadastrado, a tela de
        /// abastecimento abre com o seletor vazio e não aceita lançamento nenhum.
        /// Não há equivalente para posto: rede credenciada não tem padrão.
        /// </summary>
        private async Task SemearTiposCombustivelAsync(int empresaId)
        {
            var agora = DateTime.Now;

            await tipoCombustivelRepository.AddRangeAsync(
                TiposCombustivelPadrao.Itens.Select(nome => new TipoCombustivel
                {
                    EmpresaId = empresaId,
                    Nome = nome,
                    Ativo = true,
                    DataInclusao = agora
                }));

            LogCatalogoPadraoDeCombustivelSemeadoParaA(logger, empresaId, TiposCombustivelPadrao.Itens.Count);
        }

        private async Task SemearCategoriasVeiculoAsync(int empresaId)
        {
            var agora = DateTime.Now;

            await categoriaVeiculoRepository.AddRangeAsync(
                CategoriasVeiculoPadrao.Itens.Select(nome => new CategoriaVeiculo
                {
                    EmpresaId = empresaId,
                    Nome = nome,
                    Ativo = true,
                    DataInclusao = agora
                }));
        }

        private static readonly Action<ILogger, int, string, string, Exception?> _logEmpresaProvisionada =
            LoggerMessage.Define<int, string, string>(LogLevel.Information, default, "Empresa {Id} ({Nome}) provisionada; convite de admin enviado para {Email}");
        private static void LogEmpresaProvisionada(ILogger logger, int id, string nome, string email) => _logEmpresaProvisionada(logger, id, nome, email, null);

        private static readonly Action<ILogger, int, int, Exception?> _logCatalogoPadraoDeManutencaoSemeadoParaA =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Catálogo padrão de manutenção semeado para a empresa {EmpresaId} ({Quantidade} tipos)");
        private static void LogCatalogoPadraoDeManutencaoSemeadoParaA(ILogger logger, int empresaId, int quantidade) => _logCatalogoPadraoDeManutencaoSemeadoParaA(logger, empresaId, quantidade, null);

        private static readonly Action<ILogger, int, int, Exception?> _logCatalogoPadraoDeDespesaSemeadoParaA =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Catálogo padrão de despesa semeado para a empresa {EmpresaId} ({Quantidade} tipos)");
        private static void LogCatalogoPadraoDeDespesaSemeadoParaA(ILogger logger, int empresaId, int quantidade) => _logCatalogoPadraoDeDespesaSemeadoParaA(logger, empresaId, quantidade, null);

        private static readonly Action<ILogger, int, int, Exception?> _logCatalogoPadraoDeCombustivelSemeadoParaA =
            LoggerMessage.Define<int, int>(LogLevel.Information, default, "Catálogo padrão de combustível semeado para a empresa {EmpresaId} ({Quantidade} tipos)");
        private static void LogCatalogoPadraoDeCombustivelSemeadoParaA(ILogger logger, int empresaId, int quantidade) => _logCatalogoPadraoDeCombustivelSemeadoParaA(logger, empresaId, quantidade, null);
    }
}
