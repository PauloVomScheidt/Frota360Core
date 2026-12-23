using Asp.Versioning;
using FluentValidation;
using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Documento.Request;
using Frota360.Application.DTOs.Documento.Response;
using Frota360.Application.UseCases.Documentos.Commands.CreateDocumento;
using Frota360.Application.UseCases.Documentos.Commands.DeleteDocumento;
using Frota360.Application.UseCases.Documentos.Commands.UpdateDocumento;
using Frota360.Application.UseCases.Documentos.Queries.GetAllDocumentos;
using Frota360.Application.UseCases.Documentos.Queries.GetDocumentoById;
using Frota360.Application.UseCases.Documentos.Queries.GetResumoDocumentos;
using Frota360.Domain.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Frota360.Api.Controllers
{
    /// <summary>
    /// Vencimento dos documentos da frota (RN27). O Motorista não entra aqui: a validade da própria
    /// CNH ele lê em <c>/usuario/perfil</c>.
    /// </summary>
    [Authorize(Roles = Roles.Gestao)]
    [ApiController]
    [ApiVersion("1.0")]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class DocumentoController(IDispatcher dispatcher,
                                     IValidator<CreateDocumentoRequest> createValidator,
                                     IValidator<UpdateDocumentoRequest> updateValidator) : ControllerBase
    {
        [HttpGet]
        [ProducesResponseType<ApiResponse<IEnumerable<DocumentoResponse>>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetAll()
        {
            var documentos = await dispatcher.SendAsync(new GetAllDocumentosQuery());
            return Ok(ApiResponse<IEnumerable<DocumentoResponse>>.Ok(documentos));
        }

        [HttpGet("resumo")]
        [ProducesResponseType<ApiResponse<ResumoDocumentosResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetResumo()
        {
            var resumo = await dispatcher.SendAsync(new GetResumoDocumentosQuery());
            return Ok(ApiResponse<ResumoDocumentosResponse>.Ok(resumo));
        }

        [HttpGet("{id:int}")]
        [ProducesResponseType<ApiResponse<DocumentoResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(int id)
        {
            var documento = await dispatcher.SendAsync(new GetDocumentoByIdQuery(id));

            if (documento is null)
                return NotFound(ApiResponse<object>.Fail($"Documento {id} não encontrado."));

            return Ok(ApiResponse<DocumentoResponse>.Ok(documento));
        }

        [HttpPost]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Supervisor}")]
        [ProducesResponseType<ApiResponse<DocumentoResponse>>(StatusCodes.Status201Created)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Create([FromBody] CreateDocumentoRequest request)
        {
            var validation = await createValidator.ValidateAsync(request);

            if (!validation.IsValid)
            {
                var erros = validation.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}");
                return BadRequest(ApiResponse<object>.Fail("Dados inválidos.", erros));
            }

            var criado = await dispatcher.SendAsync(new CreateDocumentoCommand(request));
            return CreatedAtAction(nameof(GetById), new { id = criado.Id },
                ApiResponse<DocumentoResponse>.Ok(criado, "Documento cadastrado com sucesso."));
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Supervisor}")]
        [ProducesResponseType<ApiResponse<DocumentoResponse>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status422UnprocessableEntity)]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateDocumentoRequest request)
        {
            var validation = await updateValidator.ValidateAsync(request);

            if (!validation.IsValid)
            {
                var erros = validation.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}");
                return BadRequest(ApiResponse<object>.Fail("Dados inválidos.", erros));
            }

            var atualizado = await dispatcher.SendAsync(new UpdateDocumentoCommand(id, request));

            if (atualizado is null)
                return NotFound(ApiResponse<object>.Fail($"Documento {id} não encontrado."));

            return Ok(ApiResponse<DocumentoResponse>.Ok(atualizado, "Documento atualizado com sucesso."));
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = $"{Roles.Admin},{Roles.Supervisor}")]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status403Forbidden)]
        [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Delete(int id)
        {
            var deletado = await dispatcher.SendAsync(new DeleteDocumentoCommand(id));

            if (!deletado)
                return NotFound(ApiResponse<object>.Fail($"Documento {id} não encontrado."));

            return Ok(ApiResponse<object>.Ok(null!, "Documento removido com sucesso."));
        }
    }
}
