using Asp.Versioning;
using FluentValidation;
using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Indicador.Request;
using Frota360.Application.DTOs.Indicador.Response;
using Frota360.Application.UseCases.Indicadores.Commands.AlterarMetas;
using Frota360.Application.UseCases.Indicadores.Queries.GetCustoPorKm;
using Frota360.Application.UseCases.Indicadores.Queries.GetKmSemRota;
using Frota360.Application.UseCases.Indicadores.Queries.GetManutencaoNoPrazo;
using Frota360.Application.UseCases.Indicadores.Queries.GetPrecoDoCombustivel;
using Frota360.Application.UseCases.Indicadores.Queries.GetUsoDaFrota;
using Frota360.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Frota360.Api.Controllers
{
    [Authorize(Roles = Roles.Gestao)]
    [ApiController]
    [ApiVersion("1.0")]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class IndicadorController(IDispatcher dispatcher,
                                     IValidator<ConsultarIndicadorRequest> consultarValidator,
                                     IValidator<AlterarMetasRequest> metasValidator) : ControllerBase
    {
        /// <summary>Manutenção no prazo no mês (RN32), com os registros da conta. (Gestão)</summary>
        /// <response code="200">Indicador calculado</response>
        /// <response code="400">Mês inválido</response>
        /// <response code="403">Sem permissão</response>
        [HttpGet("manutencao")]
        [ProducesResponseType<ApiResponse<ManutencaoNoPrazoResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        public Task<IActionResult> ManutencaoNoPrazo([FromQuery] ConsultarIndicadorRequest request)
            => ConsultarAsync(request, new GetManutencaoNoPrazoQuery(request));

        /// <summary>Km rodados sem rota e ainda sem explicação, sobre o km do mês (RN34). (Gestão)</summary>
        /// <response code="200">Indicador calculado</response>
        /// <response code="400">Mês inválido</response>
        /// <response code="403">Sem permissão</response>
        [HttpGet("km-sem-rota")]
        [ProducesResponseType<ApiResponse<KmSemRotaResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        public Task<IActionResult> KmSemRota([FromQuery] ConsultarIndicadorRequest request)
            => ConsultarAsync(request, new GetKmSemRotaQuery(request));

        /// <summary>Quanto se pagou acima do posto mais barato usado no mês, por combustível (RN35). (Gestão)</summary>
        /// <response code="200">Indicador calculado</response>
        /// <response code="400">Mês inválido</response>
        /// <response code="403">Sem permissão</response>
        [HttpGet("combustivel")]
        [ProducesResponseType<ApiResponse<PrecoDoCombustivelResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        public Task<IActionResult> PrecoDoCombustivel([FromQuery] ConsultarIndicadorRequest request)
            => ConsultarAsync(request, new GetPrecoDoCombustivelQuery(request));

        /// <summary>Dias úteis em que cada veículo ativo teve rota (RN36). (Gestão)</summary>
        /// <response code="200">Indicador calculado</response>
        /// <response code="400">Mês inválido</response>
        /// <response code="403">Sem permissão</response>
        [HttpGet("uso")]
        [ProducesResponseType<ApiResponse<UsoDaFrotaResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        public Task<IActionResult> UsoDaFrota([FromQuery] ConsultarIndicadorRequest request)
            => ConsultarAsync(request, new GetUsoDaFrotaQuery(request));

        /// <summary>R$/km de cada veículo contra a média da categoria, em três meses (RN37). (Gestão)</summary>
        /// <response code="200">Indicador calculado</response>
        /// <response code="400">Mês inválido</response>
        /// <response code="403">Sem permissão</response>
        [HttpGet("custo-por-km")]
        [ProducesResponseType<ApiResponse<CustoPorKmResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        public Task<IActionResult> CustoPorKm([FromQuery] ConsultarIndicadorRequest request)
            => ConsultarAsync(request, new GetCustoPorKmQuery(request));

        /// <summary>Altera as metas da empresa. (Admin)</summary>
        /// <response code="200">Metas alteradas</response>
        /// <response code="400">Alguma meta fora de 1 a 100</response>
        /// <response code="403">Sem permissão</response>
        [HttpPut("metas")]
        [Authorize(Roles = Roles.Admin)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> AlterarMetas([FromBody] AlterarMetasRequest request)
        {
            var validation = await metasValidator.ValidateAsync(request);

            if (!validation.IsValid)
            {
                var erros = validation.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}");
                return BadRequest(ApiResponse<object>.Fail("Dados inválidos.", erros));
            }

            await dispatcher.SendAsync(new AlterarMetasCommand(request));
            return Ok(ApiResponse<object>.Ok(null!, "Metas alteradas com sucesso."));
        }

        private async Task<IActionResult> ConsultarAsync<T>(ConsultarIndicadorRequest request, IQuery<T> query)
        {
            var validation = await consultarValidator.ValidateAsync(request);

            if (!validation.IsValid)
            {
                var erros = validation.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}");
                return BadRequest(ApiResponse<object>.Fail("Filtro inválido.", erros));
            }

            return Ok(ApiResponse<T>.Ok(await dispatcher.SendAsync(query)));
        }
    }
}
