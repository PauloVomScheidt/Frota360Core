using Asp.Versioning;
using FluentValidation;
using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.CategoriaVeiculo.Request;
using Frota360.Application.DTOs.CategoriaVeiculo.Response;
using Frota360.Application.UseCases.CategoriasVeiculo.Commands.CreateCategoriaVeiculo;
using Frota360.Application.UseCases.CategoriasVeiculo.Commands.DeleteCategoriaVeiculo;
using Frota360.Application.UseCases.CategoriasVeiculo.Commands.UpdateCategoriaVeiculo;
using Frota360.Application.UseCases.CategoriasVeiculo.Queries.GetAllCategoriasVeiculo;
using Frota360.Application.UseCases.CategoriasVeiculo.Queries.GetCategoriaVeiculoById;
using Frota360.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Frota360.Api.Controllers
{
    [Authorize(Roles = Roles.Gestao)]
    [ApiController]
    [ApiVersion("1.0")]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class CategoriaVeiculoController(IDispatcher dispatcher,
                                       IValidator<CreateCategoriaVeiculoRequest> createValidator,
                                       IValidator<UpdateCategoriaVeiculoRequest> updateValidator) : ControllerBase
    {
        /// <summary>Catálogo de categorias de veículo da empresa. Alimenta o seletor do cadastro de veículo.</summary>
        /// <param name="apenasAtivos">Use true no formulário, para esconder as inativas.</param>
        /// <response code="200">Lista retornada com sucesso</response>
        [HttpGet]
        [ProducesResponseType<ApiResponse<IEnumerable<CategoriaVeiculoResponse>>>(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAll([FromQuery] bool apenasAtivos = false)
        {
            var categorias = await dispatcher.SendAsync(new GetAllCategoriasVeiculoQuery(apenasAtivos));
            return Ok(ApiResponse<IEnumerable<CategoriaVeiculoResponse>>.Ok(categorias));
        }

        /// <summary>Retorna uma categoria de veículo pelo id.</summary>
        /// <response code="200">Categoria retornada com sucesso</response>
        /// <response code="404">Categoria não encontrada</response>
        [HttpGet("{id:int}")]
        [ProducesResponseType<ApiResponse<CategoriaVeiculoResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(int id)
        {
            var categoria = await dispatcher.SendAsync(new GetCategoriaVeiculoByIdQuery(id));

            if (categoria is null)
                return NotFound(ApiResponse<object>.Fail($"Categoria de veículo {id} não encontrada."));

            return Ok(ApiResponse<CategoriaVeiculoResponse>.Ok(categoria));
        }

        /// <summary>Cadastra uma categoria de veículo. (Admin, Supervisor)</summary>
        /// <response code="201">Categoria criada com sucesso</response>
        /// <response code="400">Dados inválidos</response>
        /// <response code="403">Sem permissão</response>
        /// <response code="422">Já existe categoria com esse nome</response>
        [HttpPost]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Supervisor}")]
        [ProducesResponseType<ApiResponse<CategoriaVeiculoResponse>>(StatusCodes.Status201Created)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Create([FromBody] CreateCategoriaVeiculoRequest request)
        {
            var validation = await createValidator.ValidateAsync(request);

            if (!validation.IsValid)
            {
                var erros = validation.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}");
                return BadRequest(ApiResponse<object>.Fail("Dados inválidos.", erros));
            }

            var criada = await dispatcher.SendAsync(new CreateCategoriaVeiculoCommand(request));
            return CreatedAtAction(nameof(GetById), new { id = criada.Id },
                ApiResponse<CategoriaVeiculoResponse>.Ok(criada, "Categoria de veículo cadastrada com sucesso."));
        }

        /// <summary>Atualiza uma categoria de veículo. (Admin, Supervisor)</summary>
        /// <response code="200">Atualizada com sucesso</response>
        /// <response code="400">Dados inválidos</response>
        /// <response code="403">Sem permissão</response>
        /// <response code="404">Categoria não encontrada</response>
        /// <response code="422">Já existe categoria com esse nome</response>
        [HttpPut("{id:int}")]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Supervisor}")]
        [ProducesResponseType<ApiResponse<CategoriaVeiculoResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateCategoriaVeiculoRequest request)
        {
            var validation = await updateValidator.ValidateAsync(request);

            if (!validation.IsValid)
            {
                var erros = validation.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}");
                return BadRequest(ApiResponse<object>.Fail("Dados inválidos.", erros));
            }

            var atualizada = await dispatcher.SendAsync(new UpdateCategoriaVeiculoCommand(id, request));

            if (atualizada is null)
                return NotFound(ApiResponse<object>.Fail($"Categoria de veículo {id} não encontrada."));

            return Ok(ApiResponse<CategoriaVeiculoResponse>.Ok(atualizada, "Categoria de veículo atualizada com sucesso."));
        }

        /// <summary>Remove uma categoria de veículo ainda não utilizada. (Admin, Supervisor)</summary>
        /// <response code="200">Removida com sucesso</response>
        /// <response code="403">Sem permissão</response>
        /// <response code="404">Categoria não encontrada</response>
        /// <response code="422">Categoria em uso por veículos; inative-a em vez de excluir</response>
        [HttpDelete("{id:int}")]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Supervisor}")]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Delete(int id)
        {
            var deletado = await dispatcher.SendAsync(new DeleteCategoriaVeiculoCommand(id));

            if (!deletado)
                return NotFound(ApiResponse<object>.Fail($"Categoria de veículo {id} não encontrada."));

            return Ok(ApiResponse<object>.Ok(null!, "Categoria de veículo removida com sucesso."));
        }
    }
}
