using Asp.Versioning;
using FluentValidation;
using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Exportacao;
using Frota360.Application.DTOs.Importacao.Request;
using Frota360.Application.DTOs.Importacao.Response;
using Frota360.Application.UseCases.Importacoes.Commands.ImportarPlanilha;
using Frota360.Application.UseCases.Importacoes.Queries.ConferirPlanilha;
using Frota360.Application.UseCases.Importacoes.Queries.GetModeloDeImportacao;
using Frota360.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Frota360.Api.Controllers
{
    /// <summary>
    /// Carga inicial por planilha (RN30). O arquivo nunca é guardado: é lido, conferido e descartado.
    /// </summary>
    [Authorize(Roles = $"{Roles.Admin},{Roles.Supervisor}")]
    [ApiController]
    [ApiVersion("1.0")]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class ImportacaoController(IDispatcher dispatcher, IValidator<ImportarPlanilhaRequest> validator) : ControllerBase
    {
        // 2 MB de arquivo viram 2,7 MB em base64.
        private const int LimiteDoCorpo = 3 * 1024 * 1024;

        /// <summary>O .xlsx em branco, com instruções e os tipos de manutenção da empresa. (Admin, Supervisor)</summary>
        [HttpGet("modelo")]
        [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, ArquivoExportado.TipoDeConteudo)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> Modelo()
        {
            var arquivo = await dispatcher.SendAsync(new GetModeloDeImportacaoQuery());
            return File(arquivo.Conteudo, ArquivoExportado.TipoDeConteudo, arquivo.Nome);
        }

        /// <summary>Confere a planilha linha a linha, sem gravar nada. (Admin, Supervisor)</summary>
        /// <response code="200">Resultado da conferência, com os erros de cada linha</response>
        /// <response code="400">Arquivo ausente, grande demais ou que não é .xlsx</response>
        /// <response code="413">Corpo acima do limite</response>
        /// <response code="422">Arquivo que não pôde ser lido</response>
        [HttpPost("conferir")]
        [RequestSizeLimit(LimiteDoCorpo)]
        [EnableRateLimiting(LimiteDeRequisicoes.Importacao)]
        [ProducesResponseType<ApiResponse<ImportacaoConferidaResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status413PayloadTooLarge)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Conferir([FromBody] ImportarPlanilhaRequest request)
        {
            if (await RecusarAsync(request) is { } recusa)
                return recusa;

            var conferida = await dispatcher.SendAsync(new ConferirPlanilhaQuery(request));
            return Ok(ApiResponse<ImportacaoConferidaResponse>.Ok(conferida));
        }

        /// <summary>
        /// Confere de novo e grava veículos e manutenções, tudo ou nada; depois convida os motoristas. (Admin, Supervisor)
        /// </summary>
        /// <response code="200">Planilha importada</response>
        /// <response code="400">Arquivo ausente, grande demais ou que não é .xlsx</response>
        /// <response code="413">Corpo acima do limite</response>
        /// <response code="422">Planilha com erro ou sem nada novo; nada foi gravado</response>
        [HttpPost]
        [RequestSizeLimit(LimiteDoCorpo)]
        [EnableRateLimiting(LimiteDeRequisicoes.Importacao)]
        [ProducesResponseType<ApiResponse<ImportacaoConcluidaResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status413PayloadTooLarge)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Importar([FromBody] ImportarPlanilhaRequest request)
        {
            if (await RecusarAsync(request) is { } recusa)
                return recusa;

            var importada = await dispatcher.SendAsync(new ImportarPlanilhaCommand(request));
            return Ok(ApiResponse<ImportacaoConcluidaResponse>.Ok(importada, "Planilha importada com sucesso."));
        }

        private async Task<IActionResult?> RecusarAsync(ImportarPlanilhaRequest request)
        {
            var validation = await validator.ValidateAsync(request);

            return validation.IsValid
                ? null
                : BadRequest(ApiResponse<object>.Fail("Dados inválidos.",
                    validation.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}")));
        }
    }
}
